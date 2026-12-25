@echo off
rem Veszkijarat: kikapcsolja a kabelvedelmet a program nelkul. Jobb gomb, "Futtatas rendszergazdakent".
rem Emergency exit: switches cable protection off without the program. Right-click, "Run as administrator".
rem Notausgang: schaltet den Kabelschutz ohne das Programm aus. Rechtsklick, "Als Administrator ausfuehren".
net session >nul 2>&1
if errorlevel 1 (
  echo Jobb gomb a fajlon, majd "Futtatas rendszergazdakent".
  echo Right-click this file, then "Run as administrator".
  echo Rechtsklick auf die Datei, dann "Als Administrator ausfuehren".
  pause
  exit /b 1
)
reg query "HKLM\SOFTWARE\UsbVizsgalo" /v Vedelem /reg:64 >nul 2>&1
if errorlevel 1 (
  echo A kabelvedelmet nem ez a program kapcsolta be, nem nyulok semmihez.
  echo Cable protection was not switched on by this program, nothing was changed.
  echo Der Kabelschutz wurde nicht von diesem Programm eingeschaltet, nichts geaendert.
  pause
  exit /b 1
)
set K=HKLM\SOFTWARE\Policies\Microsoft\Windows\DeviceInstall\Restrictions
reg delete "%K%\DenyDeviceClasses" /f /reg:64
reg delete "%K%" /v DenyDeviceClasses /f /reg:64
reg delete "%K%" /v DenyDeviceClassesRetroactive /f /reg:64
reg delete "HKLM\SOFTWARE\UsbVizsgalo" /f /reg:64
schtasks /Delete /F /TN "USB Vizsgalo"
pnputil /scan-devices
echo.
echo Kesz. Huzd ki es dugd vissza a billentyuzetet.
echo Done. Unplug the keyboard and plug it back in.
echo Fertig. Tastatur abziehen und wieder einstecken.
pause
