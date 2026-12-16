@echo off
setlocal
cd /d "%~dp0"
echo ==========================================
echo       MINE VISUALS - C# BUILD
echo ==========================================
echo.
where dotnet >nul 2>nul
if errorlevel 1 (
 echo .NET SDK not found.
 echo You do NOT need Python for this project.
 echo To build locally, install the .NET 8 SDK:
 echo https://dotnet.microsoft.com/download/dotnet/8.0
 echo.
 echo Alternative: upload this project to GitHub and use the included Actions workflow.
 pause
 exit /b 1
)
dotnet publish "MINE VISUALS.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o "dist"
if errorlevel 1 goto fail
echo.
echo BUILD SUCCESSFUL!
echo EXE: %~dp0dist\MINE VISUALS.exe
pause
exit /b 0
:fail
echo.
echo BUILD FAILED. See errors above.
pause
exit /b 1
