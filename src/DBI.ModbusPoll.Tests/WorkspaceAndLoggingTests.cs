using System.IO.Compression;
using DBI.ModbusPoll.Core;
using Xunit;

namespace DBI.ModbusPoll.Tests;

public sealed class WorkspaceAndLoggingTests
{
    [Fact]
    public async Task ExcelTimerPublishesWhileLoggerIsRunning()
    {
        string path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.xlsx");
        try
        {
            using var logger = new ExcelLogService(path);
            var block = new PollBlock { Quantity = 1 };
            logger.LogSnapshot(block, new() { BlockId = block.Id, Registers = [321], Quality = DataQuality.Good });
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
            while (!File.Exists(path)) await Task.Delay(100, timeout.Token);
            using var workbook = ZipFile.OpenRead(path);
            using var reader = new StreamReader(workbook.GetEntry("xl/worksheets/sheet1.xml")!.Open());
            Assert.Contains("<v>321</v>", reader.ReadToEnd());
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void WorkspaceRestoresChartAndLogPreferences()
    {
        string path = Path.GetTempFileName();
        try
        {
            var series = new ChartSeriesConfig("block:7", "Flow", -12345, true, -17, false);
            var doc = new WorkspaceDocument
            {
                Chart = new ChartConfig { Open = true, WhiteBackground = false, Series = [series] },
                Logs = new LogSettings { ExcelPath = "data.xlsx", Text = new TextLogConfig
                    { FilePath = "data.csv", Delimiter = LogDelimiter.Tab, LogOnChangeOnly = true, IntervalSeconds = 2 } }
            };
            WorkspaceService.SaveWorkspace(path, doc);
            var restored = WorkspaceService.LoadWorkspace(path);
            Assert.Equal(series, Assert.Single(restored.Chart!.Series));
            Assert.False(restored.Chart.WhiteBackground);
            Assert.Equal("data.xlsx", restored.Logs.ExcelPath);
            Assert.True(restored.Logs.Text!.LogOnChangeOnly);
            Assert.Equal(LogDelimiter.Tab, restored.Logs.Text.Delimiter);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Workspace_Window_Csv_And_Mbs_RoundTrip()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"dbi-mp-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var conn = new ConnectionProfile { Name = "PLC1", Transport = ModbusTransportType.Tcp, Host = "192.168.1.10", Port = 502 };
            var block = new PollBlock { Name = "MainBlock", ConnectionId = conn.Id, SlaveId = 2, StartAddress = 10, Quantity = 4 };
            block.GetOrCreateCell(0).Name = "Temp";
            var display = block.GetOrCreateCell(0);
            display.FontFamily = "Consolas";
            display.FontSize = 14;
            display.Scaling.Enabled = true;
            display.ValueNames.Map[1] = "On";
            display.ConditionalColors.Rule1.ForegroundHex = "#AABBCC";
            block.GetOrCreateCell(0).Format = DisplayFormat.FloatABCD;

            string wsPath = Path.Combine(dir, "test.dbipoll");
            WorkspaceService.SaveWorkspace(wsPath, new WorkspaceDocument { Name = "Plant", Connections = [conn], Blocks = [block] });
            var loadedWs = WorkspaceService.LoadWorkspace(wsPath);
            Assert.Single(loadedWs.Connections);
            Assert.Single(loadedWs.Blocks);
            var restoredCell = loadedWs.Blocks[0].Cells[0];
            Assert.Equal("Temp", restoredCell.Name);
            Assert.Equal("Consolas", restoredCell.FontFamily);
            Assert.Equal(14f, restoredCell.FontSize);
            Assert.True(restoredCell.Scaling.Enabled);
            Assert.Equal("On", restoredCell.ValueNames.Map[1]);
            Assert.Equal("#AABBCC", restoredCell.ConditionalColors.Rule1.ForegroundHex);

            string winPath = Path.Combine(dir, "win.dbipollwin");
            WorkspaceService.SaveWindow(winPath, block);
            var loadedWin = WorkspaceService.LoadWindow(winPath);
            Assert.Equal((ushort)10, loadedWin.StartAddress);

            var snap = new BlockSnapshot { BlockId = block.Id, Registers = [100, 200, 300, 400], Quality = DataQuality.Good };
            string csvPath = Path.Combine(dir, "out.csv");
            WorkspaceService.ExportCsv(csvPath, block, snap);
            Assert.Contains("Temp", File.ReadAllText(csvPath));
            foreach (char delimiter in new[] { ',', ';', '\t' })
            {
                WorkspaceService.ExportCsv(csvPath, block, snap, delimiter);
                Assert.StartsWith($"Address{delimiter}PLC_Address{delimiter}", File.ReadLines(csvPath).First());
            }

            string mbsPath = Path.Combine(dir, "out.mbs");
            WorkspaceService.ExportMbs(mbsPath, block, snap);
            var mbs = WorkspaceService.LoadMbs(mbsPath);
            var store = new ModbusDataStore();
            store.LoadMbs(mbs);
            Assert.Equal((ushort)100, store.HoldingRegisters[10]);
            Assert.Equal((ushort)400, store.HoldingRegisters[13]);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void TextLog_And_ExcelLog_WriteValidFiles()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"dbi-mp-log-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var block = new PollBlock { Name = "Pump1", StartAddress = 0, Quantity = 2 };
            block.GetOrCreateCell(0).Name = "Speed";
            block.GetOrCreateCell(1).Name = "Current";

            var snap1 = new BlockSnapshot { BlockId = block.Id, Registers = [1500, 12], Quality = DataQuality.Good };
            var snap2 = new BlockSnapshot { BlockId = block.Id, Registers = [1500, 12], Quality = DataQuality.Good }; // duplicate
            var snap3 = new BlockSnapshot { BlockId = block.Id, Registers = [1520, 13], Quality = DataQuality.Good };

            string txtPath = Path.Combine(dir, "log.csv");
            using (var txt = new TextLogService(new TextLogConfig { FilePath = txtPath, LogOnChangeOnly = true, IncludeHeader = true }))
            {
                txt.LogSnapshot(block, snap1);
                txt.LogSnapshot(block, snap2);
                txt.LogSnapshot(block, snap3);
            }
            string[] lines = File.ReadAllLines(txtPath);
            Assert.Equal(3, lines.Length); // header + snap1 + snap3 (snap2 deduplicated)
            Assert.Contains("Speed", lines[0]);

            string xlsxPath = Path.Combine(dir, "log.xlsx");
            using (var xl = new ExcelLogService(xlsxPath))
            {
                xl.LogSnapshot(block, snap1);
                xl.FlushToFile();
                using (var live = ZipFile.OpenRead(xlsxPath))
                using (var reader = new StreamReader(live.GetEntry("xl/worksheets/sheet1.xml")!.Open()))
                    Assert.Contains("1500", reader.ReadToEnd());
                xl.LogSnapshot(block, snap3);
            }
            Assert.True(File.Exists(xlsxPath));
            using var zip = ZipFile.OpenRead(xlsxPath);
            Assert.NotNull(zip.GetEntry("xl/workbook.xml"));
            Assert.NotNull(zip.GetEntry("xl/worksheets/sheet1.xml"));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void DeviceProfile_BuildsPollBlocks()
    {
        var profile = new DeviceProfile
        {
            ProfileId = "dbi.test",
            Name = "Test Device",
            Registers =
            [
                new DeviceProfileRegister { Key = "temp", Name = "Temperature", Function = 3, Address = 0, Type = "float32", Unit = "°C" },
                new DeviceProfileRegister { Key = "state", Name = "State", Function = 3, Address = 2, Type = "uint16", Enum = new() { ["0"] = "Off", ["1"] = "On" } }
            ]
        };
        var blocks = WorkspaceService.BuildBlocksFromProfile(profile, "conn-1");
        Assert.Single(blocks);
        Assert.Equal((ushort)3, blocks[0].Quantity);
        Assert.Equal(DisplayFormat.FloatABCD, blocks[0].Cells[0].Format);
        Assert.True(blocks[0].Cells[2].ValueNames.Enabled);
    }
}
