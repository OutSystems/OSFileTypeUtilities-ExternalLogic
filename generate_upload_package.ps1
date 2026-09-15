if (Test-Path -Path .\OSFileUtilities_ExternalLogic.zip -PathType Leaf) {
    Remove-Item -Path .\OSFileUtilities_ExternalLogic.zip -Force
}

Set-ExecutionPolicy -Scope CurrentUser Unrestricted

dotnet publish src\OSFileUtilities_ExternalLogic\OSFileUtilities_ExternalLogic.csproj -c Release -r linux-x64 --self-contained false

Compress-Archive -Path .\src\OSFileUtilities_ExternalLogic\bin\Release\net10.0\linux-x64\publish\* -Update -DestinationPath OSFileUtilities_ExternalLogic.zip
