@echo off
setlocal
pushd "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo .NET Framework 4.x compiler not found.
  exit /b 1
)
if not exist bin mkdir bin
"%CSC%" /nologo /optimize+ /reference:System.Drawing.dll /out:bin\RoundMine.exe RoundMine.cs
if errorlevel 1 exit /b 1
if /i "%~1"=="test" (
  bin\RoundMine.exe --test
  if errorlevel 1 exit /b 1
)
echo Built bin\RoundMine.exe
popd
