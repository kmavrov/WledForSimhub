@echo off
rem Builds WledForSimHub.dll on Windows with the MSBuild that ships with the
rem .NET Framework. No Visual Studio or .NET SDK is needed. See BUILDING.md.
rem
rem   build.bat            compile to build\WledForSimHub.dll
rem   build.bat install    compile, then copy the DLL into the SimHub folder
rem                        (close SimHub first; needs a prompt run as administrator
rem                        when SimHub is under Program Files)
setlocal

set "MSBUILD=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe"
if not exist "%MSBUILD%" set "MSBUILD=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\MSBuild.exe"
if not exist "%MSBUILD%" (
  echo MSBuild was not found under %WINDIR%\Microsoft.NET. Install the .NET Framework 4.8, which SimHub also needs.
  exit /b 1
)

set "TARGET=Build"
if /i "%~1"=="install" set "TARGET=Install"

"%MSBUILD%" "%~dp0WledForSimHub.csproj" /nologo /verbosity:minimal /p:Configuration=Release /t:%TARGET%
exit /b %ERRORLEVEL%
