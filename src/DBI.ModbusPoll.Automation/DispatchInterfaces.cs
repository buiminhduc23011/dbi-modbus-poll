using System.Runtime.InteropServices;

namespace DBI.ModbusPoll.Automation;

[ComVisible(true), Guid("4BCB32C9-580D-486F-86BB-B58E9666B06D"), InterfaceType(ComInterfaceType.InterfaceIsIDispatch)]
public interface IPollApplication
{
    [DispId(1)]
    string Connection { get; set; }
    [DispId(2)]
    string Mode { get; set; }
    [DispId(3)]
    string IPAddress { get; set; }
    [DispId(4)]
    int ServerPort { get; set; }
    [DispId(5)]
    int ConnectTimeout { get; set; }
    [DispId(6)]
    int ResponseTimeout { get; set; }
    [DispId(7)]
    int DelayBetweenPolls { get; set; }
    [DispId(8)]
    string SerialPort { get; set; }
    [DispId(9)]
    int BaudRate { get; set; }
    [DispId(10)]
    int DataBits { get; set; }
    [DispId(11)]
    string Parity { get; set; }
    [DispId(12)]
    string StopBits { get; set; }
    [DispId(13)]
    void OpenConnection();
    [DispId(14)]
    void CloseConnection();
    [DispId(15)]
    IPollDocument NewDocument();
    [DispId(16)]
    IPollDocument GetDocument(int index);
    [DispId(17)]
    void ShowCommunicationTraffic();
    [DispId(18)]
    void CloseCommunicationTraffic();
    [DispId(19)]
    void SaveWorkspace(string path);
    [DispId(20)]
    void OpenWorkspace(string path);
    [DispId(21)]
    void SelectConnection(int index);
}

[ComVisible(true), Guid("6B53E3ED-1360-4CB0-A9FE-F5C68B0BA30C"), InterfaceType(ComInterfaceType.InterfaceIsIDispatch)]
public interface IPollDocument
{
    [DispId(1)]
    bool ReadResult { get; }
    [DispId(2)]
    int Rows { get; set; }
    [DispId(3)]
    bool EnableRefresh { get; set; }
    [DispId(4)]
    string ByteOrder { get; set; }
    [DispId(5)]
    ushort[] URegisters { get; }
    [DispId(6)]
    short[] SRegisters { get; }
    [DispId(7)]
    bool[] Coils { get; }
    [DispId(8)]
    float[] Floats { get; }
    [DispId(9)]
    double[] Doubles { get; }
    [DispId(10)]
    int[] Ints_32 { get; }
    [DispId(11)]
    uint[] UInts_32 { get; }
    [DispId(12)]
    long[] Ints_64 { get; }
    [DispId(13)]
    ulong[] UInts_64 { get; }
    [DispId(14)]
    void ReadCoils(int unit, int address, int quantity);
    [DispId(15)]
    void ReadDiscreteInputs(int unit, int address, int quantity);
    [DispId(16)]
    void ReadHoldingRegisters(int unit, int address, int quantity);
    [DispId(17)]
    void ReadInputRegisters(int unit, int address, int quantity);
    [DispId(18)]
    void WriteSingleRegister(int unit, int address, int value);
    [DispId(19)]
    void WriteSingleCoil(int unit, int address, bool value);
    [DispId(20)]
    void WriteMultipleRegisters(int unit, int address, ushort[] values);
    [DispId(21)]
    void WriteMultipleCoils(int unit, int address, bool[] values);
    [DispId(22)]
    void SetFormat(int offset, string format);
    [DispId(23)]
    string GetFormat(int offset);
    [DispId(24)]
    void FormatAll(string format);
    [DispId(25)]
    void SetName(int offset, string name);
    [DispId(26)]
    string GetName(int offset);
    [DispId(27)]
    void ColorsSetColors(int offset, int rule, string foreground, string background);
    [DispId(28)]
    void ColorsSetRules(int offset, int rule, string op, double threshold);
    [DispId(29)]
    void ColorsClear(int offset);
    [DispId(30)]
    void ColorsUpdateCell(int offset);
    [DispId(31)]
    void ShowWindow();
    [DispId(32)]
    void CloseWindow();
    [DispId(33)]
    void ResizeWindow(int width, int height);
    [DispId(34)]
    void ResizeAllColumns();
    [DispId(35)]
    void Save(string path);
}
