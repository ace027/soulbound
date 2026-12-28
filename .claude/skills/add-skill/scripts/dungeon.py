"""Compares the runs dungeon.sh has saved: medians with their 90% range, and the difference seed by seed."""
import pathlib, re, statistics, sys

folder = pathlib.Path(sys.argv[1])


def read(side):
    runs = {}
    for file in folder.glob(f"{side}-*.txt"):
        line = file.read_text().strip()
        found = re.search(r"RESULT (\w+), (\d+) s, lost ([\d.]+)", line)
        runs[int(file.stem.split("-")[-1])] = (found[1] == "cleared", int(found[2]), float(found[3])) if found else None
    return runs


def spread(values):
    values = sorted(values)
    at = lambda share: values[0] if len(values) == 1 else values[int(share * (len(values) - 1))] + (share * (len(values) - 1) % 1) * (values[min(int(share * (len(values) - 1)) + 1, len(values) - 1)] - values[int(share * (len(values) - 1))])
    return statistics.median(values), at(0.05), at(0.95)


def show(values, digits):
    return "-" if not values else "{:.{d}f} [{:.{d}f} to {:.{d}f}]".format(*spread(values), d=digits)


before, after = read("without"), read("with")
for name, runs in (("Without", before), ("With", after)):
    good = [r for r in runs.values() if r and r[0]]
    stuck = sum(r is None for r in runs.values())
    print(f"{name}: cleared {len(good)} of {len(runs)}{f', {stuck} stuck' if stuck else ''}; health lost {show([r[2] for r in good], 2)}; seconds {show([r[1] for r in good], 0)}")

both = [s for s in before if before[s] and after.get(s) and before[s][0] and after[s][0]]
for name, at, digits in (("health lost", 2, 2), ("seconds", 1, 0)):
    change = [after[s][at] - before[s][at] for s in both]
    if change:
        _, low, high = spread(change)
        print(f"Difference in {name}, {len(both)} seeds cleared both times: {show(change, digits)}{', no clear effect' if low <= 0 <= high else ''}")
only = lambda a, b: sum(1 for s in a if a[s] and b.get(s) and a[s][0] and not b[s][0])
print(f"Cleared only with them: {only(after, before)} seeds. Only without: {only(before, after)}.")
