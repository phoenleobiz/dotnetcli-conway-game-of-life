using System;
using System.Collections.Generic;
using System.IO;

namespace Game.Core;



/// <summary>
/// Handles parsing and writing of Conway's Game of Life files (.life / .lif) 
/// using the Life 1.06 format standard.
/// </summary>
public static class LifeFileHandler
{
	private const string Header106 = "#Life 1.06";

	/// <summary>
	/// Parses a .life file and returns a list of alive cell coordinates.
	/// </summary>
	/// <param name="filePath">The path to the .life file.</param>
	/// <returns>A list of (X, Y) coordinate tuples representing alive cells.</returns>
	public static List<Coordinate> Parse(string filePath)
	{
		var aliveCells = new List<Coordinate>();

		// GUARD: check file exist
		if (!File.Exists(filePath))
		{
			throw new FileNotFoundException($"The file {filePath} does not exist.");
		}

		string[] lines = File.ReadAllLines(filePath);

		// GUARD: check file's header signature
		if (lines.Length == 0 || !lines[0].Trim().Equals(Header106, StringComparison.OrdinalIgnoreCase))
		{
			throw new FormatException("Invalid or missing #Life 1.06 header.");
		}

		// Start parsing from line 1 (skipping the header)
		for (int i = 1; i < lines.Length; i++)
		{
			string line = lines[i].Trim();

			// Skip empty lines or standard comments (if any sneak in)
			if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#"))
			{
				continue;
			}

			// Parse coordinates
			string[] parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);

			if (parts.Length >= 2 &&
					long.TryParse(parts[0], out long x) &&
					long.TryParse(parts[1], out long y))
			{
				aliveCells.Add((x, y));
			}
			else
			{
				Console.WriteLine($"Warning: Could not parse coordinates on line {i + 1}: '{line}'");
			}
		}

		return aliveCells;
	}

	/// <summary>
	/// Writes a list of alive cell coordinates to a .life file.
	/// </summary>
	/// <param name="filePath">The destination path for the .life file.</param>
	/// <param name="aliveCells">The collection of (X, Y) coordinates to write.</param>
	public static void Save(string filePath, IEnumerable<Coordinate> aliveCells)
	{
		if (aliveCells == null)
		{
			throw new ArgumentNullException(nameof(aliveCells));
		}

		using (StreamWriter writer = new StreamWriter(filePath))
		{
			// Write the required header
			writer.WriteLine(Header106);

			// Write each coordinate pair
			foreach (var cell in aliveCells)
			{
				writer.WriteLine($"{cell.x} {cell.y}");
			}
		}
	}


	public static void PrintCoordinates(IEnumerable<Coordinate> payload) {
		foreach (var (x, y) in payload) {
			Console.WriteLine($"  ({x}, {y})");
		}
	}
}
