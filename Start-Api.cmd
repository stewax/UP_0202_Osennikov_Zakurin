@echo off
setlocal
pushd "%~dp0" || exit /b 1
dotnet run --project "TeacherHiring.Api\TeacherHiring.Api.csproj" --configuration Release --launch-profile http
set "result=%errorlevel%"
popd
if not "%result%"=="0" pause
exit /b %result%
