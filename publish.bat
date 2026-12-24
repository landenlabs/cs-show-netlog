@echo off
echo Publishing ShowNetLog as a portable, single-file executable...

:: IncludeAllContentForSelfExtract: without it the .NET 11.0.1 single-file exe crashes at startup
:: (BadImageFormatException loading WPF DirectWriteForwarder.dll). Causes harmless warning NETSDK1244.
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:PublishReadyToRun=true -p:IncludeAllContentForSelfExtract=true -o ./publish

if %ERRORLEVEL% EQU 0 (
    echo.
    echo Success! Portable executable created in the 'publish' folder.
    explorer .\publish
) else (
    echo.
    echo Error: Publish failed.
)
pause
