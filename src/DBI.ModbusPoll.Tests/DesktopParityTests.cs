#if WINDOWS
using System.Diagnostics;
using System.Windows.Forms;
using DBI.ModbusPoll.App;
using DBI.ModbusPoll.Core;
using Xunit;

namespace DBI.ModbusPoll.Tests;

public sealed class DesktopParityTests
{
    [Fact]
    public async Task NewWindowShowsTenUnnamedRowsUntilFirstRead()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                var block = new PollBlock();
                using var form = new DataWindowForm(block, () => null, new(), _ => { }, (_, _) => { }, (_, _, _) => { });
                var grid = form.Controls.OfType<DataGridView>().Single();
                Assert.Equal(10, grid.Rows.Count);
                Assert.All(grid.Rows.Cast<DataGridViewRow>(), row =>
                {
                    Assert.Equal("", row.Cells[1].Value);
                    Assert.Equal("0", row.Cells[2].Value);
                    Assert.Equal("Uncertain", row.Cells["Quality"].Value);
                });
                void RefreshWith(BlockSnapshot snapshot)
                {
                    form.UpdateSnapshot(snapshot);
                    typeof(DataWindowForm).GetMethod("FlushPendingSnapshot",
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(form, null);
                }
                RefreshWith(new() { Quality = DataQuality.Stale, ErrorMessage = "No Connection" });
                Assert.Equal("0", grid.Rows[0].Cells[2].Value);
                RefreshWith(new() { Quality = DataQuality.Good, TxCount = 1, Registers = [42] });
                Assert.Equal("42", grid.Rows[0].Cells[2].Value);
                RefreshWith(new() { Quality = DataQuality.Timeout, TxCount = 2 });
                Assert.Equal("--", grid.Rows[0].Cells[2].Value);
                completion.SetResult();
            }
            catch (Exception ex) { completion.SetException(ex); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        await completion.Task.WaitAsync(TimeSpan.FromSeconds(20));
    }

    [Fact]
    public async Task GridFiltersTwoThousandRowsAndKeepsFont()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                var block = new PollBlock { Quantity = 2000, Rows = 2000, Function = ModbusFunction.ReadCoils };
                var cell = block.GetOrCreateCell(1999);
                cell.Name = "Last coil";
                cell.FontFamily = "Consolas";
                cell.FontSize = 14;
                using var form = new DataWindowForm(block, () => null, new(), _ => { }, (_, _) => { }, (_, _, _) => { });
                var grid = form.Controls.OfType<DataGridView>().Single();
                var search = form.Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<TextBox>().First();
                var watch = Stopwatch.StartNew();
                search.Text = "Last coil";
                Assert.Single(grid.Rows.Cast<DataGridViewRow>(), r => r.Visible);
                Assert.True(grid.Rows[1999].Visible);
                Assert.Equal(14f, grid.Rows[1999].Cells[2].Style.Font!.Size);
                Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2), $"Filter took {watch.Elapsed}");
                var series = Enumerable.Range(0, 12).Select(i => new ChartSeriesConfig($"b:{i}", $"Flow {i}", -12345, true, -2, i != 3)).ToList();
                using var chart = new ChartForm(new ChartConfig { Series = series, WhiteBackground = false });
                Assert.False(chart.LinkSeries("extra", "Extra"));
                var captured = chart.CaptureSettings(true);
                Assert.False(captured.WhiteBackground);
                Assert.Equal(series, captured.Series);
                string? helpTitle = null;
                using var dismiss = new System.Windows.Forms.Timer { Interval = 100 };
                dismiss.Tick += (_, _) =>
                {
                    var help = System.Windows.Forms.Application.OpenForms.Cast<Form>().FirstOrDefault(f => f.Text.StartsWith("Help -"));
                    if (help is null) return;
                    helpTitle = help.Text;
                    help.Close();
                };
                dismiss.Start();
                var raiseHelp = typeof(Control).GetMethod("OnHelpRequested", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
                raiseHelp.Invoke(chart, [new HelpEventArgs(System.Drawing.Point.Empty)]);
                Assert.Contains("Real-time chart", helpTitle);
                completion.SetResult();
            }
            catch (Exception ex) { completion.SetException(ex); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        await completion.Task.WaitAsync(TimeSpan.FromSeconds(20));
    }
}
#endif
