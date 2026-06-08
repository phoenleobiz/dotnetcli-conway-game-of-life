using System.ComponentModel;
using Game.Core;
using Spectre.Console.Cli;



internal class GOLCommand: Command<GOLCommand.Settings>
{
	public class Settings: CommandSettings
	{
		[CommandOption("-i|--input")]
		[Description("Input Life (.life) File path")]
		public string InputFilePath { get; init; } = string.Empty;
	
		[CommandOption("-s|--steps")]
		[Description("Simulation Steps")]
		public long Steps { get; init; } = 0;

		[CommandOption("-o|--output")]
		[Description("Output Life (.life) File path")]
		public string OutputFilePath { get; init; } = string.Empty;
	
	}


	protected override int Execute(CommandContext context, Settings settings, CancellationToken cancellationToken)
	{
		// Parse CLI inputs
		var filePath = settings.InputFilePath;
		var steps = settings.Steps;

		var activeCells = LifeFileHandler.Parse(filePath);

		// Print life file content to console
		Console.WriteLine($"Parsed {activeCells.Count} alive cell(s):");
		LifeFileHandler.PrintCoordinates(activeCells);

		Console.WriteLine("\n");
		Console.WriteLine($"Simulation Steps: {steps}");
		var currState = new BoardState(activeCells);
		var nextState = GOL_Simulator.Simulate(steps, currState);
		
		Console.WriteLine($"Simulation Output: ");
		LifeFileHandler.PrintCoordinates(nextState.ActiveCells);

		// if output defined, save to file
		if (!string.IsNullOrEmpty(settings.OutputFilePath)) {
			LifeFileHandler.Save(settings.OutputFilePath, nextState.ActiveCells);
		}
		return 0;
	}
}



class Program
{
	static async Task<int> Main(string[] args)
	{
		var app = new CommandApp<GOLCommand>();
		return await app.RunAsync(args);
	}
}

