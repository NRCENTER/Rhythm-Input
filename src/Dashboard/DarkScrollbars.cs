using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class DarkScrollbars
{
	[DllImport("uxtheme.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
	private static extern int SetWindowTheme(IntPtr hwnd, string subAppName, string subIdList);

	internal static void Apply(IntPtr handle)
	{
		if (handle != IntPtr.Zero && !SystemInformation.HighContrast)
		{
			SetWindowTheme(handle, "DarkMode_Explorer", null);
		}
	}
}
