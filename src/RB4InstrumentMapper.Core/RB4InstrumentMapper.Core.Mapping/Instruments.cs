using System;
using System.Collections.Generic;
using System.Linq;

namespace RB4InstrumentMapper.Core.Mapping;

public static class Instruments
{
	private static readonly Dictionary<DeviceMapper, Instrument> entries = new Dictionary<DeviceMapper, Instrument>();

	private static int next;

	private static int learningId;

	private static readonly Queue<byte[]> history = new Queue<byte[]>();

	public static void Listen(int id)
	{
		lock (entries)
		{
			learningId = id;
			history.Clear();
		}
	}

	public static byte[][] Pending()
	{
		lock (entries)
		{
			byte[][] result = history.ToArray();
			history.Clear();
			return result;
		}
	}

	internal static void Add(DeviceMapper m, ushort v, ushort p, string source)
	{
		string text = ((m is PsWireless.Output) ? "PS RiffMaster" : ((m is RiffmasterViGEmMapper) ? "RiffMaster" : ((m is DrumsViGEmMapper) ? "Drums" : ((m is GHLGuitarViGEmMapper) ? "Six fret" : ((m is GuitarViGEmMapper) ? "Guitar" : "Legacy")))));
		string name = ((v << 16) | p) switch
		{
			242156104 => "PDP RiffMaster (Xbox One / Series X|S)", 
			242156106 => "PDP RiffMaster (PS4 Mode)", 
			242156105 => "PDP RiffMaster (PS5 Mode)", 
			121127265 => "Mad Catz RB4 Stratocaster (Xbox One)", 
			242155888 => "PDP RB4 Jaguar (Xbox One)", 
			121127522 => "Mad Catz RB4 Drums (Xbox One)", 
			242155889 => "PDP RB4 Drums (Xbox One)", 
			338691995 => "Guitar Hero Live Guitar (Xbox One)", 
			121127268 => (text == "Drums") ? "Legacy Wireless Drums (Xbox 360)" : "Legacy Wireless Guitar (Xbox 360)", 
			_ => (!(m is GHLGuitarViGEmMapper)) ? ((source == "WinUSB" && text == "Drums") ? "Legacy Wireless Drums (Xbox 360)" : ((!(source == "WinUSB") || !(text == "Guitar")) ? text : "Legacy Wireless Guitar (Xbox 360)")) : "Guitar Hero Live Guitar (Xbox One)", 
		};
		if (text != "Legacy")
		{
			m.bindings = Bindings.ForDevice(text);
		}
		Instrument instrument;
		lock (entries)
		{
			Dictionary<DeviceMapper, Instrument> dictionary = entries;
			Instrument obj = new Instrument
			{
				Id = ++next,
				Name = name,
				Kind = text,
				InputSource = source,
				Mapping = m.bindings
			};
			instrument = obj;
			dictionary[m] = obj;
		}
		instrument.CheckUsb(v, p);
	}

	internal static void UseProfile(DeviceMapper m, Bindings mapping)
	{
		lock (entries)
		{
			m.bindings = mapping;
			entries[m].Mapping = mapping;
		}
	}

	internal static int IdOf(DeviceMapper m)
	{
		lock (entries)
		{
			return entries[m].Id;
		}
	}

	internal static void History(DeviceMapper m, int missed)
	{
		lock (entries)
		{
			if (entries.TryGetValue(m, out var value))
			{
				value.HistoryAvailable = missed >= 0;
				if (missed >= 0)
				{
					value.Missed += missed;
				}
				else
				{
					value.HistoryGaps++;
				}
			}
		}
	}

	internal static void Sample(DeviceMapper m, string mode)
	{
		lock (entries)
		{
			if (entries.TryGetValue(m, out var value))
			{
				value.Sample(mode);
			}
		}
	}

	internal static void Remove(DeviceMapper m)
	{
		lock (entries)
		{
			entries.Remove(m);
		}
	}

	internal static void Report(DeviceMapper m, ReadOnlySpan<byte> data)
	{
		lock (entries)
		{
			if (!entries.TryGetValue(m, out var value))
			{
				return;
			}
			Array.Clear(value.Data, 0, 32);
			data.Slice(0, Math.Min(32, data.Length)).CopyTo(value.Data);
			value.Count++;
			if (learningId == value.Id)
			{
				if (history.Count >= 256)
				{
					history.Dequeue();
				}
				history.Enqueue((byte[])value.Data.Clone());
			}
		}
	}

	public static Instrument[] Snapshot()
	{
		lock (entries)
		{
			return entries.Values.OrderBy((Instrument i) => i.Id).Select(delegate(Instrument i)
			{
				i.UpdateRate();
				return i.Snapshot();
			}).ToArray();
		}
	}
}
