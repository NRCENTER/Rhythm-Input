using System;
using System.Diagnostics;
using System.Threading.Tasks;
using RB4InstrumentMapper.Core.Parsing;

namespace RB4InstrumentMapper.Core.Mapping;

public class Instrument
{
	public int Id;

	public int Count;

	public int Number;

	public Bindings Mapping;

	internal int Samples;

	internal int Previous;

	internal int Baseline;

	internal string Mode = "USB";

	internal long Since = Stopwatch.GetTimestamp();

	public string RateText = "Waiting for input";

	public string CheckText = "Checking input for 3 seconds…";

	public volatile uint UsbHz;

	public volatile string UsbText = "";

	private long checkStart = Stopwatch.GetTimestamp();

	private int checkBase;

	private bool complete;

	public string Name;

	public string Kind;

	public string InputSource;

	public byte[] Data = new byte[32];

	public long Missed { get; internal set; }

	public bool HistoryAvailable { get; internal set; }

	public int HistoryGaps { get; internal set; }

	internal void Sample(string mode)
	{
		if (Mode != mode)
		{
			Mode = mode;
			checkStart = Stopwatch.GetTimestamp();
			checkBase = Samples;
			complete = false;
			CheckText = "Checking input for 3 seconds…";
			Since = checkStart;
			Baseline = Samples;
			Previous = Count;
			RateText = mode;
		}
		Samples++;
	}

	internal void Check(long now)
	{
		if (complete)
		{
			return;
		}
		int num = ((Mode == "USB") ? Count : Samples);
		double num2 = (double)(now - checkStart) / (double)Stopwatch.Frequency;
		if (!(num2 < 3.0))
		{
			int num3 = num - checkBase;
			if (num3 == 0)
			{
				CheckText = "Waiting for input to measure";
				checkStart = now;
				return;
			}
			string arg = ((InputSource == "Windows GameInput") ? "Read(s)" : "Report(s)");
			CheckText = $"Connection test   {(double)num3 / num2:0.#} {arg} over {num2:0.#} s";
			complete = true;
			CaptureLifetime.Log($"{Name} #{Id} {Mode} {CheckText}");
		}
	}

	internal void CheckUsb(ushort v, ushort p)
	{
		if ((v == 3695 && (p == 584 || p == 585 || p == 586)) || (v == 5168 && p == 1947) || (v == 1848 && p == 16740))
		{
			UsbText = "Checking USB…";
			Task.Run(delegate
			{
				uint num = UsbTiming.Read(v, p);
				UsbHz = num;
				UsbText = ((num == 0) ? "USB interval unavailable" : $"USB {num} Hz");
				CaptureLifetime.Log($"{Name} #{Id} {UsbText}");
			});
		}
	}

	internal void UpdateRate()
	{
		long timestamp = Stopwatch.GetTimestamp();
		Check(timestamp);
		double num = (double)(timestamp - Since) / (double)Stopwatch.Frequency;
		if (!(num < 1.0))
		{
			int num2 = (int)Math.Round((double)(Count - Previous) / num);
			int num3 = (int)Math.Round((double)(Samples - Baseline) / num);
			RateText = ((Mode == "USB") ? $"WinUSB   /   {num2} Report(s)" : $"{Mode}   /   {num3} Read(s)   /   {num2} Input(s)");
			Previous = Count;
			Baseline = Samples;
			Since = timestamp;
		}
	}

	public Instrument Snapshot()
	{
		Instrument obj = (Instrument)MemberwiseClone();
		obj.Data = (byte[])Data.Clone();
		return obj;
	}

	public override string ToString()
	{
		if (Number <= 0)
		{
			return Name;
		}
		return Name + " #" + Number;
	}
}
