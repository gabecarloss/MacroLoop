@echo off
rem Compila MacroLoop.exe com o compilador C# que ja vem no Windows (.NET Framework 4.x).
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo csc.exe nao encontrado em "%CSC%".
  echo Ative o .NET Framework 4.x em "Ativar ou desativar recursos do Windows".
  pause
  exit /b 1
)
"%CSC%" /nologo /optimize+ /platform:x64 /target:exe /out:"%~dp0MacroLoop.exe" "%~dp0MacroLoop.cs"
if errorlevel 1 (
  echo.
  echo Falha na compilacao.
) else (
  echo.
  echo Pronto: MacroLoop.exe criado.
)
pause
