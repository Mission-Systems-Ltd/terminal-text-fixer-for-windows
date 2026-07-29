@echo off
setlocal

rem ============================================================
rem Terminal Text Fixer for Windows - build script
rem
rem Pipeline (per spec section 9.7):
rem   1. dotnet test with coverage collection
rem   2. If any test fails, abort - no publish
rem   3. dotnet publish (self-contained, single-file, partial trim)
rem   4. vpk pack -> Setup.exe + RELEASES + .nupkg in Releases/
rem
rem vpk is installed as a local tool (see .config/dotnet-tools.json),
rem so `dotnet tool restore` here pulls it down if it isn't already
rem on this machine.
rem ============================================================

set ROOT=%~dp0
pushd "%ROOT%"

rem The csproj is the single source of truth for the version. This used to be
rem hardcoded here as well, which meant bumping one and forgetting the other
rem shipped a Setup.exe whose version disagreed with the assembly - and the
rem update feed keys off the packed version, so the mismatch is silent.
echo.
echo === Reading version from csproj ===
for /f "delims=" %%v in ('dotnet msbuild TerminalTextFixer\TerminalTextFixer.csproj -getProperty:Version -nologo') do set PACKVERSION=%%v
if not defined PACKVERSION (
	echo.
	echo *** Could not read Version from TerminalTextFixer.csproj - aborting build ***
	popd
	exit /b 1
)
echo Packing version %PACKVERSION%

echo.
echo === Restoring local tools (vpk) ===
dotnet tool restore
if errorlevel 1 (
	echo.
	echo *** Tool restore failed - aborting build ***
	popd
	exit /b 1
)

echo.
echo === Running tests with coverage ===
dotnet test TerminalTextFixerForWindows.sln --collect:"XPlat Code Coverage" --settings coverlet.runsettings --results-directory TestResults
if errorlevel 1 (
	echo.
	echo *** Tests failed - aborting build ***
	popd
	exit /b 1
)

echo.
echo === Publishing (self-contained single-file) ===
rem Note: trimming is not supported with WinForms on .NET 9
rem (NETSDK1175), so the spec's TrimMode=partial is dropped here.
rem The binary is ~150-170 MB instead of ~70 MB, but trimming
rem WinForms apps reliably breaks reflection-driven plumbing.
dotnet publish TerminalTextFixer\TerminalTextFixer.csproj ^
	-c Release ^
	-r win-x64 ^
	--self-contained true ^
	-p:PublishSingleFile=true ^
	-p:IncludeNativeLibrariesForSelfExtract=true
if errorlevel 1 (
	echo.
	echo *** Publish failed - aborting build ***
	popd
	exit /b 1
)

echo.
echo === Packing with Velopack ===
dotnet vpk pack ^
	--packId TerminalTextFixerForWindows ^
	--packVersion %PACKVERSION% ^
	--packDir TerminalTextFixer\bin\Release\net9.0-windows\win-x64\publish ^
	--mainExe TerminalTextFixerForWindows.exe ^
	--packTitle "Terminal Text Fixer for Windows" ^
	--packAuthors "Mission Systems"
if errorlevel 1 (
	echo.
	echo *** vpk pack failed ***
	popd
	exit /b 1
)

rem vpk has been observed to print FTL but still return exit 0
rem (e.g. when an existing release blocks a same-version repack).
rem A missing Setup.exe is the clearest "did this actually work?"
rem signal, so check for it explicitly.
if not exist "Releases\TerminalTextFixerForWindows-win-Setup.exe" (
	echo.
	echo *** vpk pack produced no Setup.exe - check the log above ***
	popd
	exit /b 1
)

echo.
echo === Build complete ===
echo Setup.exe and update artefacts are in Releases\

popd
endlocal
