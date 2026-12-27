@echo off
rem The changing-world test: runs Godot, then the engine, and scores both by the plan's pass rule.
rem Takes about 35 minutes, or up to 10 more for each camera that must be played again. Leave the PC alone meanwhile.
rem Esc in a test window stops that test.
rem Words after the file name go to both programs, such as: run-changes.cmd --runs=1 --seconds=1
setlocal
cd /d "%~dp0"
if exist results (
    echo There already is a results folder. Rename or move it first, so old and new numbers don't mix.
    exit /b 1
)
mkdir results\godot
mkdir results\engine
mkdir results\godot-pictures

echo 1 of 4: Godot, about 16 minutes
start "" /wait Godot\SoulboundStressTest.exe -- --test=changing --quit "--out=%cd%\results\godot" %*
if not exist results\godot\*.csv (
    echo Godot saved no report, so the engine was not started. It was blocked, stopped or crashed.
    exit /b 1
)

echo 2 of 4: the engine, about 16 minutes
Engine\SoulboundEngine.exe --changes --quit "--out=%cd%\results\engine" %*
if not exist results\engine\*.csv (
    echo The engine saved no report. It was blocked, stopped or crashed.
    exit /b 1
)

echo 3 of 4: Godot's pictures, about 2 minutes
rem Apart from the measured run, because saving a picture is slow and would count against Godot. The engine took its own at the end.
rem They get the engine's names, so they are easy to compare. The first of two equal options wins, so nothing after the file name changes the moment.
start "" /wait Godot\SoulboundStressTest.exe -- --test=changing --quit --no-warmup --runs=1 --seconds=15 --mode=worst --at=9 "--out=%cd%\results\godot-pictures\9" "--pictures=%cd%\results\godot-pictures\9" %*
start "" /wait Godot\SoulboundStressTest.exe -- --test=changing --quit --no-warmup --runs=1 --seconds=15 --mode=worst --shot=1 --at=16 "--out=%cd%\results\godot-pictures\16" "--pictures=%cd%\results\godot-pictures\16" %*
start "" /wait Godot\SoulboundStressTest.exe -- --test=changing --quit --no-warmup --runs=1 --seconds=15 --mode=atonce --at=2.4 "--out=%cd%\results\godot-pictures\2.4" "--pictures=%cd%\results\godot-pictures\2.4" %*
start "" /wait Godot\SoulboundStressTest.exe -- --test=changing --quit --no-warmup --runs=1 --seconds=15 --mode=atonce --at=5 "--out=%cd%\results\godot-pictures\5" "--pictures=%cd%\results\godot-pictures\5" %*
for %%s in (In-the-fight Pulled-back War-view) do move results\godot-pictures\9\Worst-case-1-%%s.png results\godot-pictures\WorstCase-%%s-9s.png >nul
move results\godot-pictures\16\Worst-case-1-Pulled-back.png results\godot-pictures\WorstCase-Pulled-back-16s.png >nul
for %%t in (2.4 5) do move results\godot-pictures\%%t\All-at-once-1-Pulled-back.png results\godot-pictures\AllAtOnce-Pulled-back-%%ts.png >nul

echo 4 of 4: the score
Engine\SoulboundEngine.exe "--score=%cd%\results" >nul
if errorlevel 1 (
    echo The results could not be scored.
    exit /b 1
)
rem The plan: if a still run has a frame over 33 ms, that camera's whole set is played again in both programs.
rem 0 is in the fight, 1 pulled back and 2 the war view. Only the pulled-back camera sees everything fall.
for /f %%s in (results\repeat.txt) do (
    echo A still run had a hiccup, so camera %%s plays again in both programs, about 10 minutes
    mkdir results\repeat-%%s\godot
    mkdir results\repeat-%%s\engine
    if %%s==1 (
        start "" /wait Godot\SoulboundStressTest.exe -- --test=changing --quit --mode=still,normal,worst,atonce --shot=%%s "--out=%cd%\results\repeat-%%s\godot" %*
    ) else (
        start "" /wait Godot\SoulboundStressTest.exe -- --test=changing --quit --mode=still,normal,worst --shot=%%s "--out=%cd%\results\repeat-%%s\godot" %*
    )
    Engine\SoulboundEngine.exe --changes --quit --mode=scored --shot=%%s "--out=%cd%\results\repeat-%%s\engine" %*
)
Engine\SoulboundEngine.exe "--score=%cd%\results"
if errorlevel 1 exit /b 1
echo Done. Everything is in %cd%\results, and the answer is in answer.txt
