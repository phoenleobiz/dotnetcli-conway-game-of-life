using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace Game.Core;


public class Global {
	public const int CHUNK_SIZE = 64; // 64px x 64px
}


public struct BoardState {
	// Indexed Chunk
	// - RealChunks:   cells that actually live in the chunk (the source of truth).
	// - LookupChunks: real cells PLUS halo (ghost) copies of edge cells from
	//   neighbouring chunks, used only as read-only context for neighbour counting.
	public Dictionary<Coordinate, HashSet<Coordinate>> RealChunks = [];
	public Dictionary<Coordinate, HashSet<Coordinate>> LookupChunks = [];

	public BoardState() {}

	public BoardState(IEnumerable<Coordinate> activeCells) {
		ArgumentNullException.ThrowIfNull(activeCells);
		AssignToChunks(activeCells);
	}


	public static Coordinate ChunkKeyOf(Coordinate c) {
		var chunk_x = (int)Math.Floor((double)c.x / Global.CHUNK_SIZE) * Global.CHUNK_SIZE;
		var chunk_y = (int)Math.Floor((double)c.y / Global.CHUNK_SIZE) * Global.CHUNK_SIZE;
		return (chunk_x, chunk_y);
	}


	public void AssignToChunks(IEnumerable<Coordinate> activeCells) {
		foreach(var c in activeCells) {
			var (chunk_x, chunk_y) = ChunkKeyOf(c);
			var chunk_key = (chunk_x, chunk_y);

			// Real resident of this chunk (also visible in LookupChunks).
			AddToChunk(RealChunks, chunk_key, c);
			AddToChunk(LookupChunks, chunk_key, c);

			// Halo: a live cell on a chunk edge is duplicated as a GHOST into the
			// adjacent chunk(s) so each chunk can count cross-boundary neighbours.
			// Ghosts go into ActiveChunks only (read-only context), never RealChunks.
			// chunk_x / chunk_y are absolute pixel origins of this chunk.
			bool onWest  = c.x == chunk_x;
			bool onEast  = c.x == chunk_x + Global.CHUNK_SIZE - 1;
			bool onSouth = c.y == chunk_y;
			bool onNorth = c.y == chunk_y + Global.CHUNK_SIZE - 1;

			// 8 neighbouring chunks: orthogonals + the 4 diagonals (corners).
			if (onWest)            AddToChunk(LookupChunks, (chunk_x - Global.CHUNK_SIZE, chunk_y), c);
			if (onEast)            AddToChunk(LookupChunks, (chunk_x + Global.CHUNK_SIZE, chunk_y), c);
			if (onSouth)           AddToChunk(LookupChunks, (chunk_x, chunk_y - Global.CHUNK_SIZE), c);
			if (onNorth)           AddToChunk(LookupChunks, (chunk_x, chunk_y + Global.CHUNK_SIZE), c);
			if (onWest && onSouth) AddToChunk(LookupChunks, (chunk_x - Global.CHUNK_SIZE, chunk_y - Global.CHUNK_SIZE), c);
			if (onWest && onNorth) AddToChunk(LookupChunks, (chunk_x - Global.CHUNK_SIZE, chunk_y + Global.CHUNK_SIZE), c);
			if (onEast && onSouth) AddToChunk(LookupChunks, (chunk_x + Global.CHUNK_SIZE, chunk_y - Global.CHUNK_SIZE), c);
			if (onEast && onNorth) AddToChunk(LookupChunks, (chunk_x + Global.CHUNK_SIZE, chunk_y + Global.CHUNK_SIZE), c);
		}
	}


	// Adds a cell to the given chunk dictionary, creating the chunk if needed.
	static void AddToChunk(Dictionary<Coordinate, HashSet<Coordinate>> chunks, Coordinate chunkKey, Coordinate cell) {
		if (!chunks.TryGetValue(chunkKey, out var cellsInChunk)) {
			chunks[chunkKey] = cellsInChunk = [];
		}
		cellsInChunk.Add(cell);
	}


	// Deep copy: clones the dictionaries AND each HashSet so the new
	// BoardState shares no mutable state with the original.
	public BoardState(BoardState other) {
		ArgumentNullException.ThrowIfNull(other.RealChunks);
		foreach (var chunk in other.RealChunks) {
			RealChunks[chunk.Key] = [..chunk.Value];
		}
		foreach (var chunk in other.LookupChunks) {
			LookupChunks[chunk.Key] = [..chunk.Value];
		}
	}

	public readonly BoardState Copy() => new(this);


	public override readonly bool Equals([NotNullWhen(true)] object? obj) {
		if (obj is not BoardState other) {
			return false;
		} 
		
		// Compare the TRUE state (real cells), not the halo-inclusive view.
		// Collect non-empty real chunk keys from both sides so an empty/missing
		// chunk on one side is treated the same as an absent one on the other.
		var keys = new HashSet<Coordinate>();
		foreach (var chunk in RealChunks) if (chunk.Value.Count > 0) keys.Add(chunk.Key);
		foreach (var chunk in other.RealChunks) if (chunk.Value.Count > 0) keys.Add(chunk.Key);

		foreach (var key in keys) {
			var mine  = RealChunks.GetValueOrDefault(key, []);
			var their = other.RealChunks.GetValueOrDefault(key, []);
			if (!mine.SetEquals(their)) return false;
		}

		// all chunks equal state >>> TRUE
		return true;
	}

	public static bool operator ==(BoardState left, BoardState right) {
		return left.Equals(right);
	}

	public static bool operator !=(BoardState left, BoardState right) {
		return !(left == right);
	}

	public override int GetHashCode() {
		// Hash must be consistent with Equals: order-independent over real cells.
		var hash = 0;
		foreach (var chunk in RealChunks) {
			foreach (var cell in chunk.Value) {
				hash ^= cell.GetHashCode();
			}
		}
		return hash;
	}

	public override string ToString() {
		var sb = new StringBuilder();
		foreach (var chunk in RealChunks) {
			if (chunk.Value.Count == 0) continue;
			sb.Append($"[c{chunk.Key}]");
			foreach (var (x, y) in chunk.Value) {
				sb.Append($"  ({x}, {y})");
			}
		}
		return sb.ToString();
	}
}



public class GOL_Simulator
{
	public static BoardState Simulate(long steps, BoardState initialState) {
		var currState = initialState.Copy();

		for (int i = 0; i < steps; i++) {
			// Fresh board each step: never mutate the one we're enumerating,
			// and never carry over last generation's cells.
			var nextState = new BoardState();

			// Iterate every chunk that has real cells OR halo ghosts (LookupChunks
			// holds both). A chunk with no real residents but live neighbours in
			// adjacent chunks must still be visited so a birth can occur in it.
			foreach (var chunk in currState.LookupChunks) {
				if (chunk.Value.Count == 0) continue;

				var realCells = currState.RealChunks.GetValueOrDefault(chunk.Key, []);
				var survivors = SimulateOneStep(chunk.Key, realCells, chunk.Value);

				// skip
				if (survivors.Count <= 0) continue;

				// create chunk for next state
				nextState.AssignToChunks(survivors);
			}

			currState = nextState;
		}

		return currState;
	}


	// Simulates a single chunk.
	// - chunkKey:   home chunk origin; births are only emitted for this chunk.
	// - realCells:  cells that actually live here (iterated + survival-checked).
	// - lookupCells: real cells PLUS halo ghosts, used only to count live neighbours.
	static HashSet<Coordinate> SimulateOneStep(Coordinate chunkKey, HashSet<Coordinate> realCells, HashSet<Coordinate> lookupCells) {
		HashSet<Coordinate> nextActiveCells = [];

		// dictionary of dead cells neigbouring living cells
		var deadCells_liveNeighbourCount = new Dictionary<Coordinate, int>();

		// Pass 1: count neighbours around EVERY live cell in the lookup set
		// (real + halo ghosts). This both survival-checks real cells and tallies
		// dead-neighbour counts so births can be discovered even in a chunk that
		// has no real residents (only halo ghosts from neighbouring chunks).
		foreach(var c in lookupCells) {
			var liveNeigbourCount = CountLiveNeighbour(
				lookupCells,
				c,
				deadCells_liveNeighbourCount
			);

			// Only REAL cells of this chunk are candidates to survive here;
			// ghosts survive (or not) in their own home chunk.
			if (!realCells.Contains(c)) continue;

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

			// Asign to next gen
			if (isNextAlive) nextActiveCells.Add(c);
		}

		// check dead cells
		// rule 4: exactly 3 live neighbours, alive.
		// Only birth cells whose home chunk is THIS chunk, so a boundary birth
		// is emitted exactly once (by its owning chunk), not duplicated.
		foreach(var kv in deadCells_liveNeighbourCount) {
			if (kv.Value == 3 && BoardState.ChunkKeyOf(kv.Key) == chunkKey) {
				nextActiveCells.Add(kv.Key);
			}
		}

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
					// also track dead neighbour, living cells counts
					// accumulate same value
					deadCells_liveNeighbourCount[inspectedPos] = deadCells_liveNeighbourCount.GetValueOrDefault(inspectedPos, 0) + 1; 
				}
			}
		}

		return count;
	}
}
