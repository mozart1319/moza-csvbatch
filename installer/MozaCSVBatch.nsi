; Moza CSVBatch 1.0.0 installer (NSIS)
Unicode true

!include "MUI2.nsh"
!include "x64.nsh"

Name "Moza CSVBatch 1.0.0"
OutFile "MozaCSVBatch-Setup-1.0.0.exe"
InstallDir "$PROGRAMFILES64\Moza\CSVBatch"
InstallDirRegKey HKLM "Software\Moza\CSVBatch" "InstallDir"
RequestExecutionLevel admin

VIProductVersion "1.0.0.0"
VIAddVersionKey "ProductName" "Moza CSVBatch"
VIAddVersionKey "CompanyName" "Moza Creator"
VIAddVersionKey "FileDescription" "Moza CSVBatch Setup"
VIAddVersionKey "FileVersion" "1.0.0.0"
VIAddVersionKey "LegalCopyright" "Copyright (c) 2027 Moza Creator"

!define MUI_ABORTWARNING
!define MUI_FINISHPAGE_RUN "$INSTDIR\MozaCSVBatch.exe"
!define MUI_FINISHPAGE_RUN_TEXT "Run Moza CSVBatch"
!define MUI_UNFINISHPAGE_RUN_TEXT "Run Moza CSVBatch"

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_LICENSE "..\LICENSE.txt"
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_UNPAGE_FINISH

!insertmacro MUI_LANGUAGE "English"

Section "Moza CSVBatch (required)" SecMain
    SectionIn RO
    SetOutPath "$INSTDIR"
    File "..\src\CsvBatch.App\bin\Release\net48\MozaCSVBatch.exe"
    File "..\src\CsvBatch.App\bin\Release\net48\CsvBatch.Core.dll"
    File "..\src\CsvBatch.App\bin\Release\net48\MozaCSVBatch.exe.config"
    File "..\README.md"
    File "..\PRIVACY.md"
    File "..\LICENSE.txt"
    SetOutPath "$INSTDIR\samples"
    File "..\samples\sample-a.csv"
    File "..\samples\sample-b.csv"
    File "..\samples\README.txt"

    WriteRegStr HKLM "Software\Moza\CSVBatch" "InstallDir" "$INSTDIR"
    WriteRegStr HKLM "Software\Moza\CSVBatch" "Version" "1.0.0"
    WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\MozaCSVBatch" "DisplayName" "Moza CSVBatch"
    WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\MozaCSVBatch" "DisplayVersion" "1.0.0"
    WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\MozaCSVBatch" "Publisher" "Moza Creator"
    WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\MozaCSVBatch" "DisplayIcon" "$INSTDIR\MozaCSVBatch.exe"
    WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\MozaCSVBatch" "UninstallString" '"$INSTDIR\Uninstall.exe"'
    WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\MozaCSVBatch" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
    WriteRegDWORD HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\MozaCSVBatch" "NoModify" 1
    WriteRegDWORD HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\MozaCSVBatch" "NoRepair" 1
    WriteUninstaller "$INSTDIR\Uninstall.exe"
SectionEnd

Section "Start menu and desktop shortcuts" SecShortcuts
    CreateDirectory "$SMPROGRAMS\Moza CSVBatch"
    CreateShortCut "$SMPROGRAMS\Moza CSVBatch\Moza CSVBatch.lnk" "$INSTDIR\MozaCSVBatch.exe"
    CreateShortCut "$SMPROGRAMS\Moza CSVBatch\Uninstall Moza CSVBatch.lnk" "$INSTDIR\Uninstall.exe"
    CreateShortCut "$DESKTOP\Moza CSVBatch.lnk" "$INSTDIR\MozaCSVBatch.exe"
SectionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
    !insertmacro MUI_DESCRIPTION_TEXT ${SecMain} "Install Moza CSVBatch program files (required)."
    !insertmacro MUI_DESCRIPTION_TEXT ${SecShortcuts} "Create Start menu and desktop shortcuts."
!insertmacro MUI_FUNCTION_DESCRIPTION_END

Section "Uninstall"
    Delete "$DESKTOP\Moza CSVBatch.lnk"
    RMDir /r "$SMPROGRAMS\Moza CSVBatch"
    RMDir /r "$INSTDIR"
    DeleteRegKey HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\MozaCSVBatch"
    DeleteRegKey HKLM "Software\Moza\CSVBatch"
SectionEnd
