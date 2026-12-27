using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RB4InstrumentMapper.Core.Parsing;

namespace RB4InstrumentMapper.Core.Mapping;

public sealed class Bindings
{
	public sealed class Key
	{
		public string Name;

		internal int Offset;

		internal int Mask;

		public int Group
		{
			get
			{
				if (Mask != -2)
				{
					return (Mask == -1) ? 1 : 0;
				}
				return 2;
			}
		}

		public int Read(ReadOnlySpan<byte> b)
		{
			if (Offset >= b.Length)
			{
				return 0;
			}
			int num = b[Offset];
			if (Mask == -2)
			{
				if (Offset + 1 >= b.Length)
				{
					return 0;
				}
				return (short)(num | (b[Offset + 1] << 8));
			}
			if (Mask == -1)
			{
				return num;
			}
			if (Mask < 0)
			{
				return ((Mask == -3) ? (num < 128) : (num > 128)) ? 1 : 0;
			}
			return (num & Mask) >> ((Mask == 240) ? 4 : 0);
		}

		internal void Write(Span<byte> b, int value)
		{
			if (Offset >= b.Length)
			{
				return;
			}
			if (Mask == -2)
			{
				if (Offset + 1 < b.Length)
				{
					b[Offset] = (byte)value;
					b[Offset + 1] = (byte)(value >> 8);
				}
			}
			else if (Mask == -1)
			{
				b[Offset] = (byte)value;
			}
			else if (Mask < 0)
			{
				if (value != 0)
				{
					b[Offset] = (byte)((Mask != -3) ? 255u : 0u);
				}
			}
			else
			{
				int num = ((Mask == 240 || Mask == 15) ? (Math.Min(15, value) * ((Mask != 240) ? 1 : 16)) : ((value != 0) ? Mask : 0));
				b[Offset] = (byte)((b[Offset] & ~Mask) | num);
			}
		}

		internal int Value(ReadOnlySpan<byte> b)
		{
			int num = Read(b);
			if (Mask <= 0 || Mask == 240 || Mask == 15)
			{
				return num;
			}
			if (num != 0)
			{
				return 15;
			}
			return 0;
		}
	}

	public readonly Key[] Keys;

	private readonly string path;

	private readonly string kind;

	private volatile int[] map;

	private static readonly Dictionary<string, Bindings> profiles = new Dictionary<string, Bindings>();

	public string Error { get; private set; }

	public string ActiveProfile { get; private set; } = "Default";

	public int[] Copy()
	{
		return (int[])map.Clone();
	}

	public static Bindings For(string kind)
	{
		lock (profiles)
		{
			if (!profiles.TryGetValue(kind, out var value))
			{
				value = (profiles[kind] = new Bindings(kind));
			}
			return value;
		}
	}

	public static Bindings ForDevice(string type)
	{
		return new Bindings(type);
	}

	public void LoadProfile(string name, int[] assignments)
	{
		Validate(assignments);
		map = (int[])assignments.Clone();
		ActiveProfile = name;
		Error = null;
	}

	public static Bindings Preview(string type)
	{
		return new Bindings(type, preview: true);
	}

	public void PreviewKey(byte[] report, int index, int value)
	{
		if (path != null)
		{
			throw new InvalidOperationException();
		}
		Keys[index].Write(report, value);
	}

	internal Bindings(string type, bool preview = false)
	{
		kind = type;
		List<Key> keys = new List<Key>();
		if (kind == "Drums")
		{
			add("Red Pad", 2, 240);
			add("Yellow Pad", 2, 15);
			add("Blue Pad", 3, 240);
			add("Green Pad", 3, 15);
			add("Yellow Cymbol", 4, 240);
			add("Blue Cymbol", 4, 15);
			add("Green Cymbol", 5, 240);
			add("Kick 1", 1, 16);
			add("Kick 2", 1, 32);
		}
		else if (kind == "Six fret")
		{
			for (int i = 0; i < 3; i++)
			{
				add("Black " + (i + 1), 0, 2 << i);
			}
			for (int j = 0; j < 3; j++)
			{
				add("White " + (j + 1), 0, (j == 0) ? 1 : (8 << j));
			}
			add("Strum Up", 4, -3);
			add("Strum Down", 4, -4);
			add("Whammy", 6, -1);
			add("Tilt", 19, -1);
			add("Hero Power", 1, 1);
			add("Pause", 1, 2);
			add("GHTV", 1, 4);
		}
		else
		{
			string[] array = new string[5] { "Green", "Red", "Yellow", "Blue", "Orange" };
			for (int k = 0; k < 2; k++)
			{
				for (int l = 0; l < 5; l++)
				{
					add(array[l] + ((k == 0) ? "" : " [Solo]"), 5 + k, 1 << l);
				}
			}
			add("Strum Up", 1, 1);
			add("Strum Down", 1, 2);
			add("Whammy", 3, -1);
			add("Tilt", 2, -1);
			if (kind == "RiffMaster" || kind == "PS RiffMaster")
			{
				add("Stick X", 10, -2);
				add("Stick Y", 12, -2);
				add("Stick Click", 1, 64);
			}
		}
		if (kind != "Six fret")
		{
			add("Menu", 0, 4);
			add("View", 0, 8);
			add("Left", 1, 4);
			add("Right", 1, 8);
			if (kind == "Drums")
			{
				add("Up", 1, 1);
				add("Down", 1, 2);
			}
		}
		Keys = keys.ToArray();
		map = Enumerable.Range(0, Keys.Length).ToArray();
		if (preview)
		{
			return;
		}
		path = Path.Combine(CaptureLifetime.DataFolder, kind + "-v1.txt");
		try
		{
			if (File.Exists(path))
			{
				int[] a = File.ReadAllLines(path).Select(int.Parse).ToArray();
				Validate(a);
				map = a;
			}
		}
		catch (Exception)
		{
			Error = "Profile unreadable. Using defaults.";
		}
		void add(string name, int offset, int mask)
		{
			keys.Add(new Key
			{
				Name = name,
				Offset = offset,
				Mask = mask
			});
		}
	}

	private void Validate(int[] a)
	{
		if (a.Length != Keys.Length || a.Where((int t, int i) => t < 0 || t >= Keys.Length || Keys[t].Group != Keys[i].Group).Any())
		{
			throw new InvalidDataException();
		}
	}

	public void Save(int[] a)
	{
		Validate(a);
		if (path == null || ActiveProfile != "Default")
		{
			map = (int[])a.Clone();
			return;
		}
		Directory.CreateDirectory(Path.GetDirectoryName(path));
		string sourceFileName = path + Guid.NewGuid().ToString() + ".tmp";
		try
		{
			File.WriteAllLines(sourceFileName, a.Select((int i) => i.ToString()));
			if (File.Exists(path))
			{
				File.Replace(sourceFileName, path, null);
			}
			else
			{
				File.Move(sourceFileName, path);
			}
		}
		finally
		{
			if (File.Exists(sourceFileName))
			{
				File.Delete(sourceFileName);
			}
		}
		map = (int[])a.Clone();
		Error = null;
	}

	public string[] Conflicts(int[] a)
	{
		int[] old = map;
		return (from i in Enumerable.Range(0, a.Length)
			group i by a[i] into g
			where g.Count() > 1 && g.Any((int i) => old[i] != a[i])
			select string.Join(" + ", g.Select((int i) => Keys[i].Name)) + " → " + Keys[g.Key].Name).ToArray();
	}

	internal void Apply(ReadOnlySpan<byte> src, Span<byte> dst, int[] a = null)
	{
		a = a ?? map;
		src.CopyTo(dst);
		bool flag = false;
		for (int i = 0; i < a.Length; i++)
		{
			if (a[i] != i)
			{
				flag = true;
				break;
			}
		}
		if (!flag)
		{
			return;
		}
		Span<int> span = stackalloc int[Keys.Length];
		span.Clear();
		for (int j = 0; j < a.Length; j++)
		{
			if (Keys[j].Offset < src.Length)
			{
				int num = Keys[j].Value(src);
				if ((kind == "RiffMaster" || kind == "PS RiffMaster") && Keys[j].Name == "Stick Click" && src.Length > 6 && src[6] != 0)
				{
					num = 0;
				}
				if (Math.Abs(num) > Math.Abs(span[a[j]]))
				{
					span[a[j]] = num;
				}
			}
		}
		if (kind == "Six fret" && dst.Length > 4)
		{
			dst[4] = 128;
		}
		for (int k = 0; k < a.Length; k++)
		{
			Keys[k].Write(dst, span[k]);
		}
	}
}
