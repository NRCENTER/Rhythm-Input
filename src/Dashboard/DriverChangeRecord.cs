using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using RB4InstrumentMapper.Core.Parsing;

internal sealed class DriverChangeRecord : IDisposable
{
	private readonly string path;

	private readonly FileStream stream;

	private bool verified;

	private static string Folder => Path.Combine(CaptureLifetime.DataFolder, "Driver Recovery");

	private DriverChangeRecord(string path, FileStream stream)
	{
		this.path = path;
		this.stream = stream;
	}

	internal static DriverChangeRecord Start(string id)
	{
		Directory.CreateDirectory(Folder);
		string text = Path.Combine(Folder, Guid.NewGuid().ToString("N") + ".pending");
		FileStream fileStream = new FileStream(text, FileMode.CreateNew, FileAccess.Write, FileShare.None);
		DriverChangeRecord driverChangeRecord = new DriverChangeRecord(text, fileStream);
		try
		{
			byte[] bytes = Encoding.UTF8.GetBytes(id);
			fileStream.Write(bytes, 0, bytes.Length);
			fileStream.Flush(flushToDisk: true);
			return driverChangeRecord;
		}
		catch
		{
			driverChangeRecord.Complete();
			driverChangeRecord.Dispose();
			throw;
		}
	}

	internal void Complete()
	{
		verified = true;
	}

	public void Dispose()
	{
		stream.Dispose();
		if (verified)
		{
			Dismiss(path);
		}
	}

	internal static IEnumerable<(string Path, string Id)> Pending()
	{
		string[] source;
		try
		{
			source = (Directory.Exists(Folder) ? Directory.GetFiles(Folder, "*.pending") : Array.Empty<string>());
		}
		catch (IOException)
		{
			yield break;
		}
		catch (UnauthorizedAccessException)
		{
			yield break;
		}
		foreach (string item in source.OrderBy((string p) => p, StringComparer.Ordinal))
		{
			string text;
			try
			{
				using FileStream fileStream = new FileStream(item, FileMode.Open, FileAccess.Read, FileShare.Read);
				using StreamReader streamReader = new StreamReader(fileStream);
				if (fileStream.Length > 4096)
				{
					continue;
				}
				text = streamReader.ReadToEnd();
				goto IL_00f4;
			}
			catch (IOException)
			{
			}
			catch (UnauthorizedAccessException)
			{
			}
			continue;
			IL_00f4:
			if (Adapter.Model(text) != null)
			{
				yield return (Path: item, Id: text);
			}
		}
	}

	internal static bool Dismiss(string path)
	{
		try
		{
			File.Delete(path);
			return true;
		}
		catch (IOException)
		{
			return false;
		}
		catch (UnauthorizedAccessException)
		{
			return false;
		}
	}
}
