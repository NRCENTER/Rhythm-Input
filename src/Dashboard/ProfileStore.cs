using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using RB4InstrumentMapper.Core.Parsing;

internal sealed class ProfileStore
{
	private readonly string folder;

	private readonly Dictionary<string, int[]> memory = new Dictionary<string, int[]>(StringComparer.OrdinalIgnoreCase);

	internal static bool IsDefault(string s)
	{
		return string.Equals(s, "Default", StringComparison.OrdinalIgnoreCase);
	}

	internal static void Validate(string s)
	{
		if (string.IsNullOrWhiteSpace(s) || s.Length > 16 || s.Any(char.IsControl))
		{
			throw new ArgumentException("Enter a profile name of 1 to 16 characters.");
		}
		new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetByteCount(s);
	}

	internal ProfileStore(string model, bool preview, string root = null)
	{
		if (!preview)
		{
			folder = Path.Combine(root ?? Path.Combine(CaptureLifetime.DataFolder, "Profiles"), Encode(model));
		}
	}

	private static string Encode(string value)
	{
		return BitConverter.ToString(Encoding.UTF8.GetBytes(value)).Replace("-", "");
	}

	private string FileFor(string name)
	{
		return Path.Combine(folder, Encode(name.ToUpperInvariant()) + ".txt");
	}

	public string[] Names()
	{
		IEnumerable<string> source = memory.Keys;
		if (folder != null && Directory.Exists(folder))
		{
			source = from f in Directory.EnumerateFiles(folder, "*.txt")
				select File.ReadLines(f).FirstOrDefault() into n
				where !string.IsNullOrWhiteSpace(n) && n.Length <= 16
				select n;
		}
		return source.OrderBy((string n) => n, StringComparer.OrdinalIgnoreCase).ToArray();
	}

	public bool Exists(string name)
	{
		if (folder != null)
		{
			return File.Exists(FileFor(name));
		}
		return memory.ContainsKey(name);
	}

	public void Save(string name, int[] values)
	{
		Validate(name);
		if (folder == null)
		{
			memory[name] = (int[])values.Clone();
			return;
		}
		Directory.CreateDirectory(folder);
		string text = FileFor(name);
		string text2 = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".tmp");
		try
		{
			File.WriteAllLines(text2, new string[1] { name }.Concat(values.Select((int x) => x.ToString())));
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
	}

	public int[] Load(string name)
	{
		if (folder != null)
		{
			return File.ReadAllLines(FileFor(name)).Skip(1).Select(int.Parse)
				.ToArray();
		}
		return (int[])memory[name].Clone();
	}

	public void Delete(string name)
	{
		if (folder == null)
		{
			memory.Remove(name);
		}
		else
		{
			File.Delete(FileFor(name));
		}
	}
}
