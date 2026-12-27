"""A PostgreSQL of its own for one test run: made in a temporary folder, reached through a local socket, and thrown away afterwards."""
import glob, os, shutil, signal, subprocess, tempfile, time


def programs():
    found = sorted(glob.glob("/usr/lib/postgresql/*/bin"), key=lambda p: int(p.split("/")[4])) + [os.path.dirname(p) for p in [shutil.which("initdb")] if p]
    if not found:
        raise SystemExit("--saving postgres needs PostgreSQL on this machine (Ubuntu: apt-get install postgresql)")
    return found[-1]


class Postgres:
    """Every commit waits for the disk, as PostgreSQL does by default. A cloud machine's disk can answer much faster than a real one, so `disk_ms` is added to every such wait."""

    def __init__(self, cores, disk_ms):
        self.bin, self.cores, self.disk_ms = programs(), cores, disk_ms
        self.folder = tempfile.mkdtemp(prefix="soulbound-db-")
        self.data = os.path.join(self.folder, "data")
        self.user = {"user": "postgres", "group": "postgres", "extra_groups": []} if os.geteuid() == 0 else {}   # PostgreSQL refuses to run as root
        if self.user:
            shutil.chown(self.folder, "postgres", "postgres")
        self._do("initdb", "-D", self.data, "-U", "soulbound", "-A", "trust", "-E", "UTF8")
        with open(os.path.join(self.data, "postgresql.conf"), "a") as f:
            f.write(f"\nlisten_addresses = ''\nunix_socket_directories = '{self.folder}'\ncommit_delay = {int(disk_ms * 1000)}\ncommit_siblings = 0\n")
        self.start()
        self._do("createdb", "-h", self.folder, "-U", "soulbound", "soulbound")
        self.where = f"Host={self.folder};Username=soulbound;Database=soulbound"

    def _do(self, program, *args):
        subprocess.run([os.path.join(self.bin, program), *args], check=True, stdout=subprocess.DEVNULL, cwd="/", **self.user)

    def start(self):
        with open(os.path.join(self.folder, "log"), "a") as log:
            self.server = subprocess.Popen(["taskset", "-c", self.cores, os.path.join(self.bin, "postgres"), "-D", self.data], stdout=log, stderr=log, cwd="/", **self.user)
        while subprocess.run([os.path.join(self.bin, "pg_isready"), "-q", "-h", self.folder], cwd="/").returncode:
            if self.server.poll() is not None:
                raise SystemExit("PostgreSQL did not start:\n" + open(os.path.join(self.folder, "log")).read()[-2000:])
            time.sleep(0.02)

    def kill(self):
        """Stops every PostgreSQL process at once, without letting any of them finish."""
        for pid in [self.server.pid, *self._children()]:
            try:
                os.kill(pid, signal.SIGKILL)
            except ProcessLookupError:
                pass
        self.server.wait()

    def _children(self):
        out = subprocess.run(["pgrep", "-P", str(self.server.pid)], capture_output=True, text=True).stdout
        return [int(p) for p in out.split()]

    def cpu_seconds(self):
        total = 0
        for pid in [self.server.pid, *self._children()]:
            try:
                v = open(f"/proc/{pid}/stat").read().rsplit(")", 1)[1].split()
            except (FileNotFoundError, ProcessLookupError):
                continue
            total += int(v[11]) + int(v[12]) + (int(v[13]) + int(v[14]) if pid == self.server.pid else 0)
        return total / os.sysconf("SC_CLK_TCK")

    def close(self):
        if self.server.poll() is None:
            self.kill()
        shutil.rmtree(self.folder, ignore_errors=True)
