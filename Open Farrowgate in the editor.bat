@echo off
rem Opens the project in the Godot editor, to look at or change the code.
cd /d "%~dp0"
start "" "Godot\Godot_v4.7.2-stable_win64.exe" --editor --path "Farrowgate"
