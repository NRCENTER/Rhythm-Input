using System;
using System.IO;

using RB4InstrumentMapper.Core.Parsing;

namespace RB4InstrumentMapper.Core;

public static class Logging
{
	private static StreamWriter mainLog = null;

	private static readonly object mainLock = new object();

	private static bool allowMainLogCreation = false;

	private static StreamWriter packetLog = null;

	private static readonly object packetLock = new object();

	public static readonly string LogFolderPath = Path.Combine(CaptureLifetime.DataFolder, "Logs");

	public static readonly string PacketLogFolderPath = Path.Combine(CaptureLifetime.DataFolder, "PacketLogs");

	public static bool PrintVerbose { get; set; } = false;

	public static bool MainLogExists => mainLog != null;

	public static bool PacketLogExists => packetLog != null;

	public static string MainLogPath { get; private set; }

	public static string PacketLogPath { get; private set; }

	public static void WriteLine(string message)
	{
		Main_WriteLine(message);
		Console.WriteLine(message);
	}

	public static void WriteLineVerbose(string message)
	{
		Main_WriteLine(message);
		if (PrintVerbose)
		{
			Console.WriteLine(message);
		}
	}

	public static void WriteException(string message, Exception ex)
	{
		Main_WriteException(ex, message);
		Console.WriteLine(message);
		Console.WriteLine(ex.GetFirstLine());
	}

	public static void WriteExceptionVerbose(string message, Exception ex)
	{
		Main_WriteException(ex, message);
		if (PrintVerbose)
		{
			Console.WriteLine(message);
			Console.WriteLine(ex.GetFirstLine());
		}
	}

	private static string MakeDatedLogPath(string folderPath)
	{
		return Path.Combine(folderPath, $"log_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.txt");
	}

	private static StreamWriter CreateFileStream(string filePath)
	{
		try
		{
			string directoryName = Path.GetDirectoryName(filePath);
			if (!string.IsNullOrEmpty(directoryName) && !Directory.Exists(directoryName))
			{
				Directory.CreateDirectory(directoryName);
			}
			return new StreamWriter(filePath);
		}
		catch (Exception ex)
		{
			Console.WriteLine("Couldn't create log file at " + filePath);
			Console.WriteLine(ex.GetFirstLine());
			return null;
		}
	}

	public static void CreateMainLog(string filePath = null)
	{
		lock (mainLock)
		{
			if (!allowMainLogCreation || mainLog != null)
			{
				return;
			}
			if (string.IsNullOrEmpty(filePath))
			{
				filePath = MakeDatedLogPath(LogFolderPath);
			}
			mainLog = CreateFileStream(filePath);
			if (mainLog == null)
			{
				allowMainLogCreation = false;
				return;
			}
			MainLogPath = filePath;
		}
		Console.WriteLine("Created main log file at " + filePath);
	}

	public static void CreatePacketLog(string filePath = null)
	{
		lock (packetLock)
		{
			if (packetLog != null)
			{
				return;
			}
			if (string.IsNullOrEmpty(filePath))
			{
				filePath = MakeDatedLogPath(PacketLogFolderPath);
			}
			packetLog = CreateFileStream(filePath);
			if (packetLog == null)
			{
				return;
			}
			PacketLogPath = filePath;
		}
		Console.WriteLine("Created packet log file at " + filePath);
	}

	public static void Main_WriteLine(string text)
	{
		CreateMainLog();
		lock (mainLock)
		{
			mainLog?.WriteLine(GetMessageHeader(text));
		}
	}

	public static void Main_WriteException(Exception ex, string context = null)
	{
		CreateMainLog();
		lock (mainLock)
		{
			mainLog?.WriteException(ex, context);
		}
	}

	public static void Packet_WriteLine(string text)
	{
		lock (packetLock)
		{
			packetLog?.WriteLine(text);
		}
	}

	public static void CloseMainLog()
	{
		lock (mainLock)
		{
			mainLog?.Close();
			mainLog = null;
			MainLogPath = null;
		}
	}

	public static void ClosePacketLog()
	{
		lock (packetLock)
		{
			packetLog?.Close();
			packetLog = null;
			PacketLogPath = null;
		}
	}

	public static void CloseAll()
	{
		CloseMainLog();
		ClosePacketLog();
	}

	public static string GetFirstLine(this Exception ex)
	{
		if (ex == null)
		{
			return "(null exception)";
		}
		string text = ex.ToString();
		int num = text.IndexOfAny(new char[2] { '\r', '\n' });
		if (num != -1)
		{
			return text.Substring(0, num);
		}
		return text;
	}

	public static void WriteException(this StreamWriter stream, Exception ex, string context = null)
	{
		stream.WriteLine(GetMessageHeader("EXCEPTION"));
		stream.WriteLine("------------------------------");
		if (context != null)
		{
			stream.WriteLine(context);
		}
		stream.WriteLine(ex);
		stream.WriteLine("------------------------------");
	}

	private static string GetMessageHeader(string message)
	{
		return $"[{DateTime.Now:HH:mm:ss.fff}] {message}";
	}
}
