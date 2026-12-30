using System.Net;
using System.Net.Sockets;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Windows.Forms;
using TheArtOfDev.HtmlRenderer.Core;
using TheArtOfDev.HtmlRenderer.Core.Entities;
using TheArtOfDev.HtmlRenderer.WinForms;

namespace TheArtOfDev.HtmlRenderer.IntegrationTest.Controls;

/// <summary>
/// A failed load has to be visible to the application, the control itself just stays blank.
/// </summary>
[TestClass]
public class LoadErrorTests
{
    private const string Html = "<p>Hello</p>";

    [TestMethod]
    [DataRow(typeof(BrokenPanel))]
    [DataRow(typeof(BrokenLabel))]
    public void Text_WithoutARenderErrorHandler_Throws(Type type)
    {
        RunOnUiThread(() =>
        {
            using var control = Create(type);
            Assert.Throws<NullReferenceException>(() => control.Text = Html);
        });
    }

    [TestMethod]
    [DataRow(typeof(BrokenPanel))]
    [DataRow(typeof(BrokenLabel))]
    public void SetTextAsync_WithoutARenderErrorHandler_Throws(Type type)
    {
        RunOnUiThread(() =>
        {
            using var control = Create(type);
            Assert.Throws<NullReferenceException>(() => SetTextAsync(control, Html).GetAwaiter().GetResult());
        });
    }

    [TestMethod]
    [DataRow(typeof(BrokenPanel))]
    [DataRow(typeof(BrokenLabel))]
    public void Text_WithARenderErrorHandler_ReportsTheErrorAndDoesntThrow(Type type)
    {
        RunOnUiThread(() =>
        {
            using var control = Create(type);
            var errors = new List<HtmlRenderErrorEventArgs>();
            AddRenderErrorHandler(control, errors.Add);

            control.Text = Html;

            Assert.HasCount(1, errors);
            Assert.IsInstanceOfType<NullReferenceException>(errors[0].Exception);
        });
    }

    [TestMethod]
    public void Text_WithAnOnRenderErrorOverride_DoesntThrow()
    {
        RunOnUiThread(() =>
        {
            using var panel = new OverridingPanel();
            panel.Text = Html;
            Assert.AreEqual(1, panel.Errors);
        });
    }

    [TestMethod]
    [DataRow(typeof(BrokenPanel))]
    [DataRow(typeof(BrokenLabel))]
    public void Text_FailingAfterAnAsyncLoad_ThrowsOnTheUiThread(Type type)
    {
        RunOnUiThread(() =>
        {
            using var server = new StylesheetServer();
            using var control = Create(type);
            var uiThread = Environment.CurrentManagedThreadId;
            Exception? thrown = null;
            var thrownOn = 0;
            Application.ThreadException += (_, e) => (thrown, thrownOn) = (e.Exception, Environment.CurrentManagedThreadId);

            control.Text = server.Html;
            Assert.IsNull(thrown);
            server.Respond();
            PumpUntil(() => thrown != null);

            Assert.IsInstanceOfType<NullReferenceException>(thrown);
            Assert.AreEqual(uiThread, thrownOn);
        });
    }

    [TestMethod]
    [DataRow(typeof(BrokenPanel))]
    [DataRow(typeof(BrokenLabel))]
    public void Text_SetWhileNoMessageLoopRuns_ContinuesOnTheUiThread(Type type)
    {
        RunOnUiThread(() =>
        {
            using var server = new StylesheetServer();
            using var control = Create(type);
            var errorOn = 0;
            AddRenderErrorHandler(control, _ => errorOn = Environment.CurrentManagedThreadId);

            // WinForms leaves this behind when a dialog shown before Application.Run closes
            SynchronizationContext.SetSynchronizationContext(new SynchronizationContext());
            control.Text = server.Html;
            server.Respond();
            PumpUntil(() => errorOn != 0);

            Assert.AreEqual(Environment.CurrentManagedThreadId, errorOn);
        });
    }

    [TestMethod]
    [DataRow(typeof(BrokenPanel))]
    [DataRow(typeof(BrokenLabel))]
    public void Text_WithoutAnInstalledContext_ContinuesOnTheUiThread(Type type)
    {
        RunOnUiThread(() =>
        {
            using var server = new StylesheetServer();
            WindowsFormsSynchronizationContext.AutoInstall = false;
            SynchronizationContext.SetSynchronizationContext(null);
            using var control = Create(type);
            var errorOn = 0;
            AddRenderErrorHandler(control, _ => errorOn = Environment.CurrentManagedThreadId);

            control.Text = server.Html;
            server.Respond();
            PumpUntil(() => errorOn != 0);

            Assert.AreEqual(Environment.CurrentManagedThreadId, errorOn);
        });
    }

    [TestMethod]
    [DataRow(typeof(BrokenPanel))]
    [DataRow(typeof(BrokenLabel))]
    public void SetTextAsync_FailingAfterDispose_StaysSilent(Type type)
    {
        RunOnUiThread(() =>
        {
            using var server = new StylesheetServer();
            var control = Create(type);

            var load = SetTextAsync(control, server.Html);
            control.Dispose();
            server.Respond();
            PumpUntil(() => load.IsCompleted);

            Assert.IsTrue(load.IsCompletedSuccessfully);
        });
    }

    [TestMethod]
    [DataRow(typeof(BrokenPanel))]
    [DataRow(typeof(BrokenLabel))]
    public void SetTextAsync_FailingAfterBeingSuperseded_StaysSilent(Type type)
    {
        RunOnUiThread(() =>
        {
            using var server = new StylesheetServer();
            using var control = Create(type);

            var load = SetTextAsync(control, server.Html);
            control.Text = "";
            server.Respond();
            PumpUntil(() => load.IsCompleted);

            Assert.IsTrue(load.IsCompletedSuccessfully);
        });
    }

    private static Control Create(Type type) => (Control)Activator.CreateInstance(type)!;

    private static Task SetTextAsync(Control control, string html) =>
        control is HtmlPanel panel ? panel.SetTextAsync(html) : ((HtmlLabel)control).SetTextAsync(html);

    private static void AddRenderErrorHandler(Control control, Action<HtmlRenderErrorEventArgs> handler)
    {
        if (control is HtmlPanel panel)
            panel.RenderError += (_, e) => handler(e);
        else
            ((HtmlLabel)control).RenderError += (_, e) => handler(e);
    }

    private static CssData CreateBrokenCssData()
    {
        var cssData = new CssData();
        cssData.Stylesheets.Add(null!);
        return cssData;
    }

    private static void PumpUntil(Func<bool> condition)
    {
        var deadline = Environment.TickCount64 + 10_000;
        while (!condition() && Environment.TickCount64 < deadline)
        {
            Application.DoEvents();
            Thread.Sleep(1);
        }
        Assert.IsTrue(condition(), "Timed out");
    }

    private static void RunOnUiThread(Action action)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException, true);
                SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
                action();
            }
            catch (Exception ex)
            {
                failure = ExceptionDispatchInfo.Capture(ex);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure?.Throw();
    }

    private sealed class BrokenPanel : HtmlPanel
    {
        public BrokenPanel() => _baseCssData = CreateBrokenCssData();
    }

    private sealed class BrokenLabel : HtmlLabel
    {
        public BrokenLabel() => _baseCssData = CreateBrokenCssData();
    }

    private sealed class OverridingPanel : HtmlPanel
    {
        public OverridingPanel() => _baseCssData = CreateBrokenCssData();

        public int Errors { get; private set; }

        protected override void OnRenderError(HtmlRenderErrorEventArgs e) => Errors++;
    }

    /// <summary>
    /// Holds back an empty stylesheet until <see cref="Respond"/>, so the load is still running when the setter returns.
    /// </summary>
    private sealed class StylesheetServer : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly ManualResetEventSlim _respond = new();

        public StylesheetServer()
        {
            _listener.Start();
            _ = Task.Run(async () =>
            {
                using var client = await _listener.AcceptTcpClientAsync();
                var stream = client.GetStream();
                _ = await stream.ReadAsync(new byte[4096]);
                _respond.Wait();
                await stream.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/css\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"));
            });
        }

        public string Html => $"<link rel='stylesheet' href='http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/a.css'>{LoadErrorTests.Html}";

        public void Respond() => _respond.Set();

        public void Dispose()
        {
            _respond.Set();
            _listener.Stop();
        }
    }
}
