using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Controls;
using TheArtOfDev.HtmlRenderer.Core;
using TheArtOfDev.HtmlRenderer.Core.Entities;
using TheArtOfDev.HtmlRenderer.WPF;

namespace TheArtOfDev.HtmlRenderer.IntegrationTest.Controls;

/// <summary>
/// The WPF counterpart of <see cref="LoadErrorTests"/>, here the error is a routed event a parent can handle.
/// </summary>
[TestClass]
public class WpfLoadErrorTests
{
    private const string Html = "<p>Hello</p>";

    [TestMethod]
    public void Text_WithoutARenderErrorHandler_Throws()
    {
        RunOnUiThread(() =>
        {
            var panel = new BrokenPanel();
            Assert.Throws<NullReferenceException>(() => panel.Text = Html);
        });
    }

    [TestMethod]
    public void Text_WithARenderErrorHandler_DoesntThrow()
    {
        RunOnUiThread(() =>
        {
            var errors = new List<HtmlRenderErrorEventArgs>();
            var panel = new BrokenPanel();
            panel.RenderError += (_, e) => errors.Add(e.Data);

            panel.Text = Html;

            Assert.HasCount(1, errors);
            Assert.IsInstanceOfType<NullReferenceException>(errors[0].Exception);
        });
    }

    [TestMethod]
    public void Text_WithAHandlerOnAParent_DoesntThrow()
    {
        RunOnUiThread(() =>
        {
            var calls = 0;
            var panel = new BrokenPanel();
            var parent = new Grid { Children = { panel } };
            parent.AddHandler(HtmlControl.RenderErrorEvent, new RoutedEventHandler<HtmlRenderErrorEventArgs>((_, _) => calls++));

            panel.Text = Html;

            Assert.AreEqual(1, calls);
        });
    }

    [TestMethod]
    public void Text_WithAPlainRoutedEventHandlerReadingTheError_DoesntThrow()
    {
        RunOnUiThread(() =>
        {
            Exception? error = null;
            var panel = new BrokenPanel();
            panel.AddHandler(HtmlControl.RenderErrorEvent,
                new RoutedEventHandler((_, e) => error = ((RoutedEventArgs<HtmlRenderErrorEventArgs>)e).Data.Exception));

            panel.Text = Html;

            Assert.IsInstanceOfType<NullReferenceException>(error);
        });
    }

    [TestMethod]
    public void Text_WithAPlainRoutedEventHandlerSettingHandled_DoesntThrow()
    {
        RunOnUiThread(() =>
        {
            var calls = 0;
            var panel = new BrokenPanel();
            panel.AddHandler(HtmlControl.RenderErrorEvent, new RoutedEventHandler((_, e) =>
            {
                calls++;
                e.Handled = true;
            }));

            panel.Text = Html;

            Assert.AreEqual(1, calls);
        });
    }

    private static void RunOnUiThread(Action action)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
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
        public BrokenPanel()
        {
            _baseCssData = new CssData();
            _baseCssData.Stylesheets.Add(null!);
        }
    }
}
