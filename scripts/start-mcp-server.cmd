@echo off
rem Starts the MCP server from a copy of its build, so the build folder is never held by a running session and
rem src\McpServer can be built while Claude sessions use the server. Claude Code runs this for each session over
rem stdio: nothing but the server may write to stdout, so every other step is silenced.
rem
rem 1. Builds src\McpServer quietly; if that fails (code mid-edit), the last good build is used.
rem 2. Copies the build to a folder of its own under %LOCALAPPDATA%\MCPFM\mcp-server.
rem 3. Runs the copy, passing stdin, stdout and stderr straight through.
rem Copies more than a day old are removed when no session runs them any longer.
setlocal
set "PROJECT=%~dp0..\src\McpServer"
set "BUILD=%PROJECT%\bin\Debug\net10.0"
set "RUNS=%LOCALAPPDATA%\MCPFM\mcp-server"
set "RUN=%RUNS%\%RANDOM%-%RANDOM%-%RANDOM%"

dotnet build "%PROJECT%" --nologo -v q -p:CopyRetryCount=0 >nul 2>&1

if not exist "%BUILD%\McpServer.exe" (
    echo The MCP server isn't built: run dotnet build "%PROJECT%". 1>&2
    exit /b 1
)

if exist "%RUNS%" forfiles /p "%RUNS%" /d -1 /c "cmd /c if @isdir==TRUE rmdir /s /q @path" >nul 2>&1
robocopy "%BUILD%" "%RUN%" /E /NFL /NDL /NJH /NJS /NP >nul 2>&1

"%RUN%\McpServer.exe" %*
