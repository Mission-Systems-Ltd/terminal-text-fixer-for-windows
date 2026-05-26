@echo off
setlocal

rem ============================================================
rem Terminal Text Fixer for Windows - clean script
rem Removes build output, test results, and Velopack release artefacts.
rem ============================================================

set ROOT=%~dp0
pushd "%ROOT%"

echo Cleaning bin / obj ...
for /d /r %%d in (bin obj) do (
	if exist "%%d" rmdir /s /q "%%d"
)

echo Cleaning TestResults ...
if exist TestResults rmdir /s /q TestResults

echo Cleaning Releases ...
if exist Releases rmdir /s /q Releases

echo Cleaning publish ...
if exist publish rmdir /s /q publish

echo Done.

popd
endlocal
