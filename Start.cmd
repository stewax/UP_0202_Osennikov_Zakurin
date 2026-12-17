@echo off
setlocal
pushd "%~dp0" || exit /b 1
dotnet run --project "TeacherHiring.Wpf\TeacherHiring.Wpf.csproj" --configuration Release --no-launch-profile
set "result=%errorlevel%"
popd
if not "%result%"=="0" (
    echo Check that .NET 8 SDK is installed and MySQL is running. See README.md.
    pause
)
exit /b %result%
