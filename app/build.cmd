@echo off
setlocal
set "csc=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%csc%" (echo .NET Framework C# compiler was not found. & exit /b 1)
set "destination=%~1"
if not defined destination set "destination=%~dp0..\Kanshan-Windows-x64.exe"
set "assets=%~dp0assets"
"%csc%" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 "/out:%destination%" "%~dp0Program.cs" "%~dp0Features.cs" "%~dp0Online.cs" "%~dp0ConnectionDialog.cs" "%~dp0Experiences.cs" "%~dp0Workspace.cs" "%~dp0Drafts.cs" "%~dp0Ideas.cs" "%~dp0Dispatch.cs" "%~dp0FreeModels.cs" "%~dp0DispatchLive.cs" "%~dp0PetActivity.cs" "%~dp0PetWindow.cs" /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll /reference:System.Net.Http.dll /reference:System.Security.dll "/win32icon:%assets%\kanshan.ico" "/resource:%assets%\idle.gif,idle.gif" "/resource:%assets%\wave.gif,wave.gif" "/resource:%assets%\sleepy.gif,sleepy.gif" "/resource:%assets%\playful.gif,playful.gif" "/resource:%assets%\working.gif,working.gif" "/resource:%assets%\thinking.gif,thinking.gif" "/resource:%assets%\avatar.png,avatar.png"
exit /b %errorlevel%








