@echo off
rem Runs the Godot stress test, then the engine, and scores the engine against that Godot run.
rem Takes about 25 minutes. Leave the PC alone meanwhile. Esc in a test window stops that test.
rem Words after the file name go to both programs, such as: run-both.cmd --runs=1 --seconds=1
setlocal
cd /d "%~dp0"
if exist results (
    echo There already is a results folder. Rename or move it first, so old and new numbers don't mix.
    exit /b 1
)
mkdir results\godot
mkdir results\godot-pictures
mkdir results\engine

echo 1 of 3: Godot, about 13 minutes
start "" /wait Godot\SoulboundStressTest.exe -- --quit "--out=%cd%\results\godot" %*
set "CSV="
for %%f in (results\godot\*.csv) do set "CSV=%%f"
if not defined CSV (
    echo Godot saved no report, so the engine was not started. It was blocked, stopped or crashed.
    exit /b 1
)

echo 2 of 3: Godot's pictures, about 2 minutes
rem Apart from the measured run, because saving a picture is slow and would count against Godot.
start "" /wait Godot\SoulboundStressTest.exe -- --quit --no-warmup --runs=1 --mode=designed "--out=%cd%\results\godot-pictures" "--pictures=%cd%\results\godot-pictures" %*
start "" /wait Godot\SoulboundStressTest.exe -- --quit --no-warmup --runs=1 --mode=worst "--out=%cd%\results\godot-pictures" "--pictures=%cd%\results\godot-pictures" %*

echo 3 of 3: the engine, about 8 minutes
Engine\SoulboundEngine.exe --quit "--out=%cd%\results\engine" "--godot=%CSV%" %*
if not exist results\engine\*.csv (
    echo The engine saved no report. It was blocked, stopped or crashed.
    exit /b 1
)
echo Done. Everything is in %cd%\results
