@echo off 
REM War3ft Complete RPG Platform - Windows Deployment 
echo Deploying War3ft RPG Platform to CS2 server... 
copy *.dll ..\cs2\addons\counterstrikesharp\plugins\ 
copy *.json ..\cs2\addons\counterstrikesharp\plugins\ 
if exist content xcopy content ..\cs2\addons\counterstrikesharp\plugins\content\ /E /I /H /Y 
echo War3ft RPG Platform deployed successfully! 
pause 
