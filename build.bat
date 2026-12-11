@echo off
rem Build the mod and copy AnyGms.dll into the game folder (BepInEx\plugins\AnyGms)
dotnet build -c Release -p:Deploy=true
pause
