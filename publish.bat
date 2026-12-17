@echo off
cd /d "%~dp0"
echo Building Vesper.exe ...
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
if errorlevel 1 (
  echo.
  echo The build FAILED. If Vesper is running, exit it and try again.
  echo If that isn't it, copy the red text above and show it to Claude.
  pause
  exit /b 1
)
rem Clear the build scraps so this folder stays ready to upload.
rmdir /s /q bin obj 2>nul
echo.
echo Done. Find Vesper.exe in the "publish" folder.
pause
