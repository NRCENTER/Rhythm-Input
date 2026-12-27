using System;
using System.Globalization;
using System.IO;
using System.Threading;

namespace RB4InstrumentMapper.Core.Parsing;

public static class InstrumentTiming
{
	private static readonly uint[] models = new uint[7] { 242156104u, 242156106u, 242156105u, 121127265u, 242155888u, 121127522u, 242155889u };

	private static readonly uint[] values = new uint[models.Length];

	private static readonly object gate = new object();

	private static string folder = CaptureLifetime.Folder;

	private static string FileFor(int i)
	{
		return Path.Combine(folder, "rate-" + models[i].ToString("X8") + ".txt");
	}

	public static bool Parse(string text, out uint rate)
	{
		if (uint.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out rate) && rate >= 1)
		{
			return rate <= 9999;
		}
		return false;
	}

	public static uint Default(int index)
	{
		if (index >= 3)
		{
			return 125u;
		}
		return 250u;
	}

	public static void Load()
	{
		lock (gate)
		{
			for (int i = 0; i < models.Length; i++)
			{
				if (i == 2)
				{
					continue;
				}
				uint value = Default(i);
				try
				{
					if (File.Exists(FileFor(i)) && Parse(File.ReadAllText(FileFor(i)), out var rate))
					{
						value = rate;
					}
				}
				catch (IOException)
				{
				}
				catch (UnauthorizedAccessException)
				{
				}
				Volatile.Write(ref values[i], value);
			}
		}
	}

	public static void Set(int index, uint rate)
	{
		if (index == 2)
		{
			index = 1;
		}
		if ((uint)index >= models.Length || rate < 1 || rate > 9999)
		{
			throw new ArgumentOutOfRangeException();
		}
		lock (gate)
		{
			Directory.CreateDirectory(folder);
			string text = FileFor(index);
			string text2 = text + "." + Guid.NewGuid().ToString("N");
			try
			{
				File.WriteAllText(text2, rate.ToString(CultureInfo.InvariantCulture));
				if (File.Exists(text))
				{
					File.Replace(text2, text, null);
				}
				else
				{
					File.Move(text2, text);
				}
			}
			finally
			{
				if (File.Exists(text2))
				{
					File.Delete(text2);
				}
			}
			Volatile.Write(ref values[index], rate);
		}
	}

	public static uint Get(int index)
	{
		if (index == 2)
		{
			index = 1;
		}
		if ((uint)index >= models.Length)
		{
			return 0u;
		}
		uint num = Volatile.Read(ref values[index]);
		if (num != 0)
		{
			return num;
		}
		return Default(index);
	}

	public static uint Target(ushort vendor, ushort product)
	{
		return Get(Array.IndexOf(models, (uint)((vendor << 16) | product)));
	}
}
