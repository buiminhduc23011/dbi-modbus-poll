# Windows x64 OLE automation

Build the solution and register the Release comhost for the current Windows user from 64-bit PowerShell. Keep the entire output folder at its registered path. The host requires the x64 .NET 8 Desktop Runtime.

```powershell
dotnet build DBI.ModbusPoll.sln -c Release
$register = Resolve-Path src/DBI.ModbusPoll.Automation/bin/Release/net8.0-windows/Register-Automation.ps1
& $register
```

Start a TCP simulator on loopback port 1502 with writable holding register 0. The following example writes and reads that register.

```powershell
$app = New-Object -ComObject DBIModbusPoll.Application
$app.IPAddress = '127.0.0.1'
$app.ServerPort = 1502
$app.OpenConnection()
try {
    $doc = $app.NewDocument()
    $doc.WriteSingleRegister(1, 0, 123)
    $doc.ReadHoldingRegisters(1, 0, 1)
    $doc.URegisters[0]
} finally { $app.CloseConnection() }
```

Application.NewDocument binds a document to that application. Creating DBIModbusPoll.Document directly binds to the latest application in the host process. Document offsets and protocol addresses start at zero. ByteOrder accepts ABCD, BADC, CDAB, DCBA. Connection accepts a ModbusTransportType name. Names and DISPIDs for the late-bound API are in DispatchInterfaces.cs.

Close clients and run `& $register -Unregister` before moving the folder. For development, regenerate Automation.tlb from Automation.idl in an x64 Visual Studio developer prompt using Windows SDK MIDL with /env x64 and /tlb Automation.tlb.
