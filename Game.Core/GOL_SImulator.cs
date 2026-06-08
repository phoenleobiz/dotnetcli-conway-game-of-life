using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace Game.Core;



public struct BoardState {
	public HashSet<Coordinate> ActiveCells = [];

	public BoardState() {}
	public BoardState(IEnumerable<Coordinate> activeCells) {
		ArgumentNullException.ThrowIfNull(activeCells);
		ActiveCells = [..activeCells];
	}

	public BoardState(HashSet<Coordinate> activeCells) {
		ArgumentNullException.ThrowIfNull(activeCells);
		ActiveCells = [..activeCells];	
	}

	public override readonly bool Equals([NotNullWhen(true)] object? obj) {
		return obj is BoardState other && ActiveCells.SetEquals(other.ActiveCells);
	}

	public static bool operator ==(BoardState left, BoardState right) {
		return left.Equals(right);
	}

	public static bool operator !=(BoardState left, BoardState right) {
		return !(left == right);
	}

	public override int GetHashCode() {
		var hash = new HashCode();
		foreach (var cell in ActiveCells.OrderBy(c => c.x).ThenBy(c => c.y)) 
		{
			hash.Add(cell);
		}
		return hash.ToHashCode();
	}

	public override string ToString() {
		var sb = new StringBuilder();
		foreach (var (x, y) in ActiveCells) {
			sb.Append($"  ({x}, {y})");
		}
		return sb.ToString();
	}
}



public class GOL_Simulator
{
	public static BoardState Simulate(long steps, BoardState initialState) {
		HashSet<Coordinate> state = initialState.ActiveCells; 
		
		for (int i = 0; i < steps; i++) {
			state = SimulateOneStep(state);
		}

		return new BoardState(state);
	}


	static HashSet<Coordinate> SimulateOneStep(HashSet<Coordinate> currState) {
		// copy initial state for simulation
		HashSet<Coordinate> currActiveCells = [..currState];
		HashSet<Coordinate> nextActiveCells = [];

		// dictionary of dead cells neigbouring living cells
		var deadCells_liveNeighbourCount = new Dictionary<Coordinate, int>();

		// iterate for each active cells
		foreach(var c in currActiveCells) {
			var liveNeigbourCount = CountLiveNeighbour(currActiveCells, c, deadCells_liveNeighbourCount);
			
			// check survival
			var isNextAlive = liveNeigbourCount switch 
			{
				// rule 1: underpopulation, live neighbours < 2, die
				< 2 => false,

				// rule 2: live neighbours count 2 - 3, alive
				(>= 2) and (<= 3) => true,

				// rule 3: overpopulation, live neigbours > 3, die
				> 3 => false,
			};

			// Console.WriteLine($"cell: {c}, live neighbour: {liveNeigbourCount}, isNextAlive: {isNextAlive}");

			// Asign to next gen
			if (isNextAlive) nextActiveCells.Add(c);
		}

		// check dead cells
		// rule 4: exactly 3 live neighbours, alive
		foreach(var kv in deadCells_liveNeighbourCount) {
			if (kv.Value == 3) nextActiveCells.Add(kv.Key);
		}

		// return copy
		return nextActiveCells;
	}



	static int CountLiveNeighbour(
		HashSet<Coordinate> activeCells, 
		Coordinate pos,
		Dictionary<Coordinate, int> deadCells_liveNeighbourCount
	) {
		var count = 0;

		for (int dx = -1; dx <= 1; dx++) {
			for (int dy = -1; dy <= 1; dy++) {
				// skip current cell
				if (dx == 0 && dy == 00) continue;

				// check 64 signed integer bound, skip count if wall
				// x bound
				if (dx > 0 && pos.x > long.MaxValue - dx) continue;
				if (dx < 0 && pos.x < long.MinValue - dx) continue;
				
				// y bound
				if (dy > 0 && pos.y > long.MaxValue - dy) continue;
				if (dy < 0 && pos.y < long.MinValue - dy) continue;

				// check if neigbour alive
				var inspectedPos = (pos.x + dx, pos.y + dy);
				if (activeCells.Contains(inspectedPos)) {
					count++;
				}
				else {
					// also track dead neigbour, living cells counts
					// accumulate same value
					deadCells_liveNeighbourCount[inspectedPos] = deadCells_liveNeighbourCount.GetValueOrDefault(inspectedPos, 0) + 1; 
				}
			}
		}

		return count;
	}
}
