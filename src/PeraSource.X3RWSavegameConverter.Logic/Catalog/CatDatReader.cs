using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace PeraSource.X3RWSavegameConverter.Logic.Catalog;

public readonly record struct CatEntry(string MemberPath, long Offset, int Size);

public static class CatDatReader
{
	private static string NormalizeCatPath(string path) =>
		path.Replace('\\', '/').ToLowerInvariant();

	public static IReadOnlyList<CatEntry> ReadCatIndex(string catPath)
	{
		var raw = File.ReadAllBytes(catPath);
		var decodedBytes = new byte[raw.Length];
		for (var i = 0; i < raw.Length; i++)
		{
			decodedBytes[i] = (byte)(raw[i] ^ ((0xDB + i) & 0xFF));
		}

		var decoded = Encoding.Latin1.GetString(decodedBytes);
		var lines = decoded
			.Split(["\r\n", "\n", "\r"], StringSplitOptions.None)
			.Where(static line => !string.IsNullOrWhiteSpace(line))
			.ToList();

		var entries = new List<CatEntry>(Math.Max(0, lines.Count - 1));
		long offset = 0;
		for (var i = 1; i < lines.Count; i++)
		{
			var line = lines[i];
			var lastSpace = line.LastIndexOf(' ');
			if (lastSpace <= 0)
			{
				throw new InvalidDataException($"Invalid catalog entry line in '{catPath}': '{line}'");
			}

			var memberPath = line[..lastSpace];
			var size = int.Parse(line[(lastSpace + 1)..], CultureInfo.InvariantCulture);
			entries.Add(new CatEntry(memberPath, offset, size));
			offset += size;
		}

		return entries;
	}

	public static byte[] ReadCatMember(string catPath, string targetPath)
	{
		var wanted = NormalizeCatPath(targetPath);
		var datPath = Path.ChangeExtension(catPath, ".dat");
		foreach (var entry in ReadCatIndex(catPath))
		{
			if (NormalizeCatPath(entry.MemberPath) == wanted)
			{
				using var fs = new FileStream(datPath, FileMode.Open, FileAccess.Read, FileShare.Read);
				fs.Seek(entry.Offset, SeekOrigin.Begin);
				var buf = new byte[entry.Size];
				fs.ReadExactly(buf, 0, entry.Size);
				for (var i = 0; i < buf.Length; i++)
				{
					buf[i] ^= 0x33;
				}
				return buf;
			}
		}

		throw new KeyNotFoundException($"'{targetPath}' not found in '{catPath}'");
	}

	/// <summary>
	/// Resolve the highest-priority L/&lt;objName&gt;.obj in a game or mod folder (loose file &gt; highest numbered .cat).
	/// </summary>
	public static (string SourceDescription, byte[] Data)? FindKcObjectInLayer(string layerDir, string objName = "x3story")
	{
		var suffix = $"l/{objName.ToLowerInvariant()}.obj";

		foreach (var rel in new[] { Path.Combine("L", $"{objName}.obj"), Path.Combine("l", $"{objName}.obj") })
		{
			var loose = Path.Combine(layerDir, rel);
			if (File.Exists(loose))
			{
				return (loose, File.ReadAllBytes(loose));
			}
		}

		if (!Directory.Exists(layerDir))
		{
			return null;
		}

		var catFiles = Directory.GetFiles(layerDir, "*.cat")
			.OrderBy(static p =>
			{
				var stem = Path.GetFileNameWithoutExtension(p);
				var isDigits = stem.Length > 0 && stem.All(char.IsAsciiDigit);
				return isDigits ? 0 : 1;
			})
			.ThenBy(static p =>
			{
				var stem = Path.GetFileNameWithoutExtension(p);
				return stem.Length > 0 && stem.All(char.IsAsciiDigit)
					? int.Parse(stem, CultureInfo.InvariantCulture)
					: 0;
			})
			.ThenBy(static p => Path.GetFileName(p).ToLowerInvariant(), StringComparer.Ordinal)
			.ToList();

		(string CatPath, string MemberPath)? best = null;
		foreach (var cat in catFiles)
		{
			IReadOnlyList<CatEntry> entries;
			try
			{
				entries = ReadCatIndex(cat);
			}
			catch
			{
				continue;
			}

			foreach (var entry in entries)
			{
				var norm = NormalizeCatPath(entry.MemberPath);
				if (norm == suffix || norm.EndsWith("/" + suffix, StringComparison.Ordinal))
				{
					best = (cat, entry.MemberPath);
				}
			}
		}

		if (best is null)
		{
			return null;
		}

		var (bestCat, bestMember) = best.Value;
		return ($"{bestCat}::{bestMember}", ReadCatMember(bestCat, bestMember));
	}
}
