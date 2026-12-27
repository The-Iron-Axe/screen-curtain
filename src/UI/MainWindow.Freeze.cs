using System;
using System.Collections.Generic;
using System.Threading;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace ScreenCurtain
{
    internal sealed partial class MainWindow
    {
        private readonly List<FrozenFrameForm> frozenFrames = new();
        private readonly DropDownButton freezeButton = new() { Name = "FreezeMenu", VerticalAlignment = VerticalAlignment.Center };
        private readonly MenuFlyoutItem releaseLast = new() { Text = "解除最近冻结    Ctrl+Alt+U" };
        private readonly MenuFlyoutItem releaseAll = new() { Text = "解除全部冻结" };
        private readonly MenuFlyoutItem annotateLast = new() { Text = "标注最近冻结" };
        private readonly Forms.ToolStripMenuItem trayAnnotateLast = new("标注最近冻结");
        private readonly Forms.ToolStripMenuItem trayReleaseLast = new("解除最近冻结    Ctrl+Alt+U");
        private readonly Forms.ToolStripMenuItem trayReleaseAll = new("解除全部冻结");

        private void SetupFreezeControls()
        {
            var menu = new MenuFlyout();
            var start = new MenuFlyoutItem { Text = "框选冻结    Ctrl+Alt+F" };
            start.Click += (s, e) => DispatcherQueue.TryEnqueue(BeginFreeze);
            annotateLast.Click += (s, e) => DispatcherQueue.TryEnqueue(AnnotateLast);
            releaseLast.Click += (s, e) => ReleaseLastFrame();
            releaseAll.Click += (s, e) => ReleaseAllFrames();
            menu.Items.Add(start);
            menu.Items.Add(annotateLast);
            menu.Items.Add(new MenuFlyoutSeparator());
            menu.Items.Add(releaseLast);
            menu.Items.Add(releaseAll);
            freezeButton.Flyout = menu;
            ToolTipService.SetToolTip(freezeButton, "关闭鼠标穿透时，双击冻结画面开始标注，右键解除冻结。");
            trayMenu.Items.Add(new Forms.ToolStripSeparator());
            trayMenu.Items.Add("框选冻结    Ctrl+Alt+F", null, (s, e) => DispatcherQueue.TryEnqueue(BeginFreeze));
            trayAnnotateLast.Click += (s, e) => DispatcherQueue.TryEnqueue(AnnotateLast);
            trayMenu.Items.Add(trayAnnotateLast);
            trayReleaseLast.Click += (s, e) => ReleaseLastFrame();
            trayReleaseAll.Click += (s, e) => ReleaseAllFrames();
            trayMenu.Items.Add(trayReleaseLast);
            trayMenu.Items.Add(trayReleaseAll);
            UpdateFreezeControls();
        }

        private void UpdateFreezeControls()
        {
            int n = frozenFrames.Count;
            freezeButton.Content = n == 0 ? "冻结画面" : $"已冻结 {n} 处";
            annotateLast.IsEnabled = trayAnnotateLast.Enabled = n > 0;
            releaseLast.IsEnabled = releaseAll.IsEnabled = trayReleaseLast.Enabled = trayReleaseAll.Enabled = n > 0;
        }

        private void AnnotateLast()
        {
            if (frozenFrames.Count > 0) AnnotateFrame(frozenFrames[^1]);
        }

        private void AnnotateFrame(FrozenFrameForm frame)
        {
            if (closing || selecting || HasSettingsDialog || !frozenFrames.Contains(frame)) return;
            foreach (var other in frozenFrames)
                if (other != frame) other.Toolbar?.Close();
            frame.BeginAnnotation();
            MaintainOverlayOrder();
        }

        private void FinishAnnotations()
        {
            foreach (var frame in frozenFrames) frame.Toolbar?.Close();
        }

        private void BeginFreeze() => SelectFrame(FrozenFrameForm.Snapshot);

        private void SelectFrame(Func<Drawing.Rectangle, Drawing.Bitmap> snapshot)
        {
            if (closing || selecting || HasSettingsDialog || temporarySpotlights.Count != 0) return;
            FinishAnnotations();
            bool restore = AppWindow.IsVisible && (AppWindow.Presenter is not OverlappedPresenter presenter ||
                presenter.State != OverlappedPresenterState.Minimized);
            var previous = SynchronizationContext.Current;
            selecting = true;
            try
            {
                if (restore) AppWindow.Hide();
                // Keep visible masks in place throughout capture. Only the picker and panel disappear.
                using var picker = new SelectionForm(SelectionShape.Rectangle, Forms.SystemInformation.VirtualScreen, freeze: true);
                selection = picker;
                if (picker.ShowDialog() != Forms.DialogResult.OK || picker.Result == null || closing) return;
                picker.Hide();
                var area = picker.Result.Bounds;
                AddFrozenFrame(area.Location, snapshot(area));
            }
            catch (Exception ex) when (ex is System.Runtime.InteropServices.ExternalException
                or OutOfMemoryException or ArgumentException or InvalidOperationException)
            {
                if (Testing) throw;
                Forms.MessageBox.Show("无法冻结所选画面。请重试或缩小选区。\n" + ex.Message,
                    "屏幕遮罩", Forms.MessageBoxButtons.OK, Forms.MessageBoxIcon.Warning);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
                selection = null;
                selecting = false;
                if (!closing)
                {
                    RefreshMasks();
                    if (restore) ShowController();
                    ScheduleResourceCleanup();
                }
            }
        }

        internal FrozenFrameForm AddFrozenFrame(Drawing.Point location, Drawing.Bitmap pixels)
        {
            FrozenFrameForm frame = null;
            try
            {
                frame = new FrozenFrameForm(location, pixels, PassThrough.IsOn);
                frame.ReleaseRequested += ReleaseFrame;
                frame.AnnotationRequested += AnnotateFrame;
                frame.Show();
                frame.SetPassThrough(PassThrough.IsOn);
                frozenFrames.Add(frame);
            }
            catch
            {
                if (frame != null) frame.Dispose(); else pixels.Dispose();
                throw;
            }
            UpdateFreezeControls();
            UpdateState();
            MaintainOverlayOrder();
            return frame;
        }

        private void ReleaseFrame(FrozenFrameForm frame)
        {
            if (!frozenFrames.Remove(frame)) return;
            frame.Dispose();
            UpdateFreezeControls();
            UpdateState();
        }
        internal void ReleaseLastFrame()
        {
            if (!selecting && frozenFrames.Count > 0) ReleaseFrame(frozenFrames[^1]);
        }
        internal void ReleaseAllFrames()
        {
            foreach (var frame in frozenFrames) frame.Dispose();
            frozenFrames.Clear();
            if (!closing) { UpdateFreezeControls(); UpdateState(); }
        }
    }
}
