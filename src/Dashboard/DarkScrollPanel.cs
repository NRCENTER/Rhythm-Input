using System;
using System.Windows.Forms;

internal sealed class DarkScrollPanel : Panel
{
	protected override void OnHandleCreated(EventArgs e)
	{
		base.OnHandleCreated(e);
		DarkScrollbars.Apply(base.Handle);
	}
}
