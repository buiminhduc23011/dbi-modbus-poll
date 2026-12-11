using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;

namespace DBI.ModbusPoll.Core;

public enum LogDelimiter
{
    Comma,
    Tab,
    FixedSpace,
    Semicolon
}

public sealed class TextLogConfig
{
    public string FilePath { get; set; } = string.Empty;
    public LogDelimiter Delimiter { get; set; } = LogDelimiter.Comma;
    public int IntervalSeconds { get; set; } = 0; // 0 = every poll
    public bool LogOnChangeOnly { get; set; }
    public bool LogErrors { get; set; } = true;
    public bool IncludeAddress { get; set; } = true;
    public bool IncludeDate { get; set; } = true;
    public bool IncludeMilliseconds { get; set; } = true;
    public bool IncludeHeader { get; set; } = true;
    public bool AppendToFile { get; set; } = true;
    public bool AutoFlush { get; set; } = true;
    public bool NewFileAtMidnight { get; set; }
}

public sealed class TextLogService : IDisposable
{
    private readonly TextLogConfig _config;
    private readonly object _gate = new();
    private StreamWriter? _writer;
    private DateOnly _currentDate;
    private DateTimeOffset _lastWrite = DateTimeOffset.MinValue;
    private string? _lastValuesKey;
    private bool _headerWritten;

    public TextLogService(TextLogConfig config)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        OpenWriter(DateOnly.FromDateTime(DateTime.Now));
    }

    public string CurrentFilePath { get; private set; } = string.Empty;

    public void LogSnapshot(PollBlock block, BlockSnapshot snapshot)
    {
        lock (_gate)
        {
            if (_writer is null) return;

            var now = DateTimeOffset.Now;
            var today = DateOnly.FromDateTime(now.Date);
            if (_config.NewFileAtMidnight && today != _currentDate)
                OpenWriter(today);

            if (snapshot.Quality != DataQuality.Good && !_config.LogErrors)
                return;

            if (_config.IntervalSeconds > 0 && (now - _lastWrite).TotalSeconds < _config.IntervalSeconds)
                return;

            string[] formatted = ExtractFormattedValues(block, snapshot);
            string valuesKey = string.Join("|", formatted) + "|" + snapshot.Quality;
            if (_config.LogOnChangeOnly && valuesKey == _lastValuesKey)
                return;

            string sep = _config.Delimiter switch
            {
                LogDelimiter.Tab => "\t",
                LogDelimiter.Semicolon => ";",
                LogDelimiter.FixedSpace => "  ",
                _ => ","
            };

            if (_config.IncludeHeader && !_headerWritten)
            {
                var headers = new List<string> { "Time" };
                for (int i = 0; i < block.Quantity; i++)
                {
                    ushort addr = (ushort)(block.StartAddress + i);
                    string name = block.Cells.TryGetValue(i, out var c) && !string.IsNullOrWhiteSpace(c.Name)
                        ? c.Name
                        : (_config.IncludeAddress ? $"Addr_{addr}" : $"Col_{i}");
                    headers.Add(name);
                }
                headers.Add("Status");
                _writer.WriteLine(string.Join(sep, headers));
                _headerWritten = true;
            }

            string timeFmt = _config.IncludeDate
                ? (_config.IncludeMilliseconds ? "yyyy-MM-dd HH:mm:ss.fff" : "yyyy-MM-dd HH:mm:ss")
                : (_config.IncludeMilliseconds ? "HH:mm:ss.fff" : "HH:mm:ss");

            var row = new List<string> { now.ToString(timeFmt, CultureInfo.InvariantCulture) };
            row.AddRange(formatted);
            row.Add(snapshot.Quality == DataQuality.Good ? "OK" : (snapshot.ErrorMessage ?? snapshot.Quality.ToString()));

            _writer.WriteLine(string.Join(sep, row));
            if (_config.AutoFlush) _writer.Flush();

            _lastWrite = now;
            _lastValuesKey = valuesKey;
        }
    }

    private void OpenWriter(DateOnly date)
    {
        _writer?.Dispose();
        _currentDate = date;
        _headerWritten = false;

        string target = _config.FilePath;
        if (_config.NewFileAtMidnight)
        {
            string dir = Path.GetDirectoryName(target) ?? ".";
            string name = Path.GetFileNameWithoutExtension(target);
            string ext = Path.GetExtension(target);
            target = Path.Combine(dir, $"{name}_{date:yyyyMMdd}{ext}");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(target))!);
        bool exists = File.Exists(target) && new FileInfo(target).Length > 0;
        _writer = new StreamWriter(target, _config.AppendToFile, Encoding.UTF8);
        if (_config.AppendToFile && exists) _headerWritten = true;
        CurrentFilePath = target;
    }

    private static string[] ExtractFormattedValues(PollBlock block, BlockSnapshot snapshot)
    {
        bool isBit = ModbusAddress.IsBitFunction(block.Function);
        string[] values = new string[block.Quantity];
        for (int i = 0; i < block.Quantity; i++)
        {
            if (isBit)
                values[i] = i < snapshot.Coils.Length ? (snapshot.Coils[i] ? "1" : "0") : "--";
            else if (i < snapshot.Registers.Length)
            {
                var cell = block.GetOrCreateCell(i);
                values[i] = ValueCodec.FormatRegister(snapshot.Registers, i, cell.Format, cell.Scaling, cell.ValueNames).Text;
            }
            else
                values[i] = "--";
        }
        return values;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _writer?.Dispose();
            _writer = null;
        }
    }
}

/// <summary>Zero-dependency OpenXML (.xlsx) logger with one worksheet per data window.</summary>
public sealed class ExcelLogService : IDisposable
{
    private readonly string _filePath;
    private readonly int _maxRowsPerSheet;
    private readonly object _gate = new();
    private sealed class Sheet : IDisposable
    {
        internal readonly FileStream Spool = new(Path.GetTempFileName(), FileMode.Open, FileAccess.ReadWrite,
            FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.DeleteOnClose);
        internal int Rows;
        internal required string Name;
        internal void Append(List<string> values)
        {
            var xml = new StringBuilder().Append("<row>");
            foreach (var value in values)
            {
                if (Rows > 0 && double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number))
                    xml.Append($"<c><v>{value}</v></c>");
                else xml.Append($"<c t=\"inlineStr\"><is><t xml:space=\"preserve\">{SecurityElement.Escape(value)}</t></is></c>");
            }
            Spool.Write(Encoding.UTF8.GetBytes(xml.Append("</row>").ToString()));
            Rows++;
        }
        public void Dispose() => Spool.Dispose();
    }
    private readonly Dictionary<string, Sheet> _sheets = new();
    private readonly object _flushGate = new();
    private readonly Timer _timer;
    private long _version;
    private long _savedVersion;
    private bool _disposed;
    public string? LastFlushError { get; private set; }

    public ExcelLogService(string filePath, int maxRowsPerSheet = 100_000)
    {
        _filePath = filePath;
        _maxRowsPerSheet = Math.Clamp(maxRowsPerSheet, 10, 1_048_576);
        _timer = new Timer(_ =>
        {
            try { FlushToFile(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { LastFlushError = ex.Message; }
        }, null, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5));
    }

    public string FilePath => _filePath;

    public void LogSnapshot(PollBlock block, BlockSnapshot snapshot)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (!_sheets.TryGetValue(block.Id, out var sheet))
            {
                string stem = SanitizeSheetName(block.Name);
                string name = stem;
                for (int suffix = 2; _sheets.Values.Any(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase)); suffix++)
                {
                    string tail = $" ({suffix})";
                    name = stem[..Math.Min(stem.Length, 31 - tail.Length)] + tail;
                }
                sheet = new Sheet { Name = name };
                _sheets.Add(block.Id, sheet);
                var header = new List<string> { "Timestamp" };
                for (int i = 0; i < block.Quantity; i++)
                {
                    var cell = block.GetOrCreateCell(i);
                    header.Add(string.IsNullOrWhiteSpace(cell.Name) ? $"{block.StartAddress + i}" : cell.Name);
                }
                header.Add("Status");
                sheet.Append(header);
            }

            if (sheet.Rows >= _maxRowsPerSheet) return;

            bool isBit = ModbusAddress.IsBitFunction(block.Function);
            var row = new List<string> { snapshot.Timestamp.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture) };
            for (int i = 0; i < block.Quantity; i++)
            {
                if (isBit)
                    row.Add(i < snapshot.Coils.Length ? (snapshot.Coils[i] ? "1" : "0") : "");
                else if (i < snapshot.Registers.Length)
                {
                    var cell = block.GetOrCreateCell(i);
                    row.Add(ValueCodec.FormatRegister(snapshot.Registers, i, cell.Format, cell.Scaling, cell.ValueNames).Text);
                }
                else row.Add("");
            }
            row.Add(snapshot.Quality == DataQuality.Good ? "OK" : (snapshot.ErrorMessage ?? snapshot.Quality.ToString()));
            sheet.Append(row);
            _version++;
        }
    }

    public void FlushToFile()
    {
        lock (_flushGate)
        {
            (Sheet Sheet, long Length)[] sheets;
            long version;
            lock (_gate)
            {
                if (_savedVersion == _version || _disposed) return;
                version = _version;
                sheets = _sheets.Values.Select(sheet =>
                {
                    sheet.Spool.Flush();
                    return (sheet, sheet.Spool.Length);
                }).ToArray();
            }
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_filePath))!);
            string temp = _filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var fs = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var zip = new ZipArchive(fs, ZipArchiveMode.Create)) WriteWorkbook(zip, sheets);
                File.Move(temp, _filePath, overwrite: true);
                _savedVersion = version;
                LastFlushError = null;
            }
            finally { File.Delete(temp); }
        }
    }

    private static void WriteWorkbook(ZipArchive zip, (Sheet Sheet, long Length)[] sheets)
    {
        var sheetNames = sheets.Select(s => s.Sheet.Name).ToList();

        // [Content_Types].xml
        var ct = new StringBuilder();
        ct.Append("""<?xml version="1.0" encoding="UTF-8"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">""");
        ct.Append("""<Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>""");
        ct.Append("""<Default Extension="xml" ContentType="application/xml"/>""");
        ct.Append("""<Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>""");
        for (int i = 0; i < sheetNames.Count; i++)
            ct.Append($"""<Override PartName="/xl/worksheets/sheet{i + 1}.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>""");
        ct.Append("</Types>");
        WriteEntry(zip, "[Content_Types].xml", ct.ToString());

        // _rels/.rels
        WriteEntry(zip, "_rels/.rels",
            """<?xml version="1.0" encoding="UTF-8"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/></Relationships>""");

        // xl/workbook.xml & xl/_rels/workbook.xml.rels
        var wb = new StringBuilder("""<?xml version="1.0" encoding="UTF-8"?><workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets>""");
        var wbRels = new StringBuilder("""<?xml version="1.0" encoding="UTF-8"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">""");
        for (int i = 0; i < sheetNames.Count; i++)
        {
            string escaped = SecurityElement.Escape(sheetNames[i]) ?? $"Sheet{i + 1}";
            wb.Append($"""<sheet name="{escaped}" sheetId="{i + 1}" r:id="rId{i + 1}"/>""");
            wbRels.Append($"""<Relationship Id="rId{i + 1}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet{i + 1}.xml"/>""");
        }
        wb.Append("</sheets></workbook>");
        wbRels.Append("</Relationships>");
        WriteEntry(zip, "xl/workbook.xml", wb.ToString());
        WriteEntry(zip, "xl/_rels/workbook.xml.rels", wbRels.ToString());

        // Worksheets
        for (int i = 0; i < sheetNames.Count; i++)
        {
            var (sheet, remaining) = sheets[i];
            using var source = new FileStream(sheet.Spool.Name, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var target = zip.CreateEntry($"xl/worksheets/sheet{i + 1}.xml").Open();
            target.Write("""<?xml version="1.0" encoding="UTF-8"?><worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetData>"""u8);
            byte[] buffer = new byte[65536];
            while (remaining > 0)
            {
                int n = source.Read(buffer, 0, (int)Math.Min(buffer.Length, remaining));
                if (n == 0) throw new EndOfStreamException("Truncated worksheet spool");
                target.Write(buffer, 0, n);
                remaining -= n;
            }
            target.Write("</sheetData></worksheet>"u8);
        }
    }

    private static void WriteEntry(ZipArchive zip, string path, string content)
    {
        var entry = zip.CreateEntry(path, CompressionLevel.Optimal);
        using var sw = new StreamWriter(entry.Open(), Encoding.UTF8);
        sw.Write(content);
    }

    private static string SanitizeSheetName(string name)
    {
        char[] invalid = ['\\', '/', '?', '*', '[', ']', ':'];
        string clean = new string(name.Where(ch => !invalid.Contains(ch)).ToArray()).Trim();
        if (string.IsNullOrEmpty(clean)) clean = "Sheet1";
        return clean.Length > 31 ? clean[..31] : clean;
    }

    public void Dispose()
    {
        lock (_flushGate)
        lock (_gate)
        {
            if (_disposed) return;
            FlushToFile();
            _timer.Dispose();
            _disposed = true;
            foreach (var sheet in _sheets.Values) sheet.Dispose();
        }
    }
}
