using System;
using System.IO;
using System.Windows;

namespace ScreenShotManager.Shared.Helpers;

public static class ClipboardHelper
{
    /// <summary>Asks Windows to keep this clipboard content out of clipboard history (Win+V) and cloud clipboard.</summary>
    public static void KeepOutOfHistory(DataObject data)
    {
        data.SetData("ExcludeClipboardContentFromMonitorProcessing", new MemoryStream(new byte[] { 0 }));
        data.SetData("CanIncludeInClipboardHistory", new MemoryStream(BitConverter.GetBytes(0)));
        data.SetData("CanUploadToCloudClipboard", new MemoryStream(BitConverter.GetBytes(0)));
    }
}
