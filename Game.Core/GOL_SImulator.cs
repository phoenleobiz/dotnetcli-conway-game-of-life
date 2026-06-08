using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace Game.Core;


public class Global {
	public const int CHUNK_SIZE = 64; // 64px x 64px
}


public struct BoardState {
	// Indexed Chunk: cells that actually live in each chunk (the source of truth).
	// No halo/ghost duplication is stored — the simulator reads a 1-cell border
	// from neighbouring chunks on demand (see GOL_Simulator).
	public Dictionary<Coordinate, HashSet<Coordinate>> RealChunks = [];

	public BoardState() {}

	public BoardState(IEnumerable<Coordinate> activeCells) {
		ArgumentNullException.ThrowIfNull(activeCells);
		AssignToChunks(activeCells);
	}


	public static Coordinate ChunkKeyOf(Coordinate c) {
		return (FloorChunk(c.x), FloorChunk(c.y));
	}

	// Exact integer floor to a multiple of CHUNK_SIZE. Avoids double precision
	// loss and int truncation that break near long.MinValue / long.MaxValue.
	static long FloorChunk(long v) {
		long size = Global.CHUNK_SIZE;
		long mod = v % size;
		if (mod < 0) mod += size;   // C# % is sign-of-dividend; make it floor-mod
		return v - mod;
	}


	public void AssignToChunks(IEnumerable<Coordinate> activeCells) {
		foreach(var c in activeCells) {
			AddToChunk(RealChunks, ChunkKeyOf(c), c);
		}
	}


	// Adds a cell to the given chunk dictionary, creating the chunk if needed.
	static void AddToChunk(Dictionary<Coordinate, HashSet<Coordinate>> chunks, Coordinate chunkKey, Coordinate cell) {
		if (!chunks.TryGetValue(chunkKey, out var cellsInChunk)) {
			chunks[chunkKey] = cellsInChunk = [];
		}
		cellsInChunk.Add(cell);
	}


	// Deep copy: clones the dictionary AND each HashSet so the new
	// BoardState shares no mutable state with the original.
	public BoardState(BoardState other) {
		ArgumentNullException.ThrowIfNull(other.RealChunks);
		foreach (var chunk in other.RealChunks) {
			RealChunks[chunk.Key] = [..chunk.Value];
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
	
	public readonly HashSet<Coordinate> ToMergedChunks() {
		return [..RealChunks.Values.SelectMany(cells => cells)];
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

			// Candidate chunks = chunks with real cells PLUS their 8 neighbours.
			// An empty chunk adjacent to live cells can still receive a birth, so
			// it must be visited even though it has no residents of its own.
			foreach (var chunkKey in CandidateChunks(currState)) {
				var realCells = currState.RealChunks.GetValueOrDefault(chunkKey, []);
				var survivors = SimulateChunk(currState, chunkKey, realCells);

				// skip
				if (survivors.Count <= 0) continue;

				// create chunk for next state
				nextState.AssignToChunks(survivors);
			}

			currState = nextState;
		}

		return currState;
	}


	// Set of chunk keys to simulate this step: every chunk holding real cells,
	// plus each of their 8 neighbouring chunks (where a birth could land).
	// Neighbour keys that would overflow the int64 chunk grid are skipped.
	static HashSet<Coordinate> CandidateChunks(BoardState state) {
		int S = Global.CHUNK_SIZE;
		var result = new HashSet<Coordinate>();

		foreach (var kv in state.RealChunks) {
			if (kv.Value.Count == 0) continue;
			var (cx, cy) = kv.Key;

			for (int dx = -1; dx <= 1; dx++) {
				for (int dy = -1; dy <= 1; dy++) {
					// guard against int64 overflow at the grid extremes.
					if (dx < 0 && cx < long.MinValue + S) continue;
					if (dx > 0 && cx > long.MaxValue - S) continue;
					if (dy < 0 && cy < long.MinValue + S) continue;
					if (dy > 0 && cy > long.MaxValue - S) continue;

					result.Add((cx + dx * S, cy + dy * S));
				}
			}
		}

		return result;
	}


	// Simulates a single chunk using a per-chunk neighbour tally.
	//
	// The tally is built by scattering +1 into all 8 neighbours of every live
	// cell that can influence this chunk: the chunk's own residents, plus a
	// 1-cell-thick HALO read on demand from the 8 neighbouring chunks. The halo
	// is read, never stored, so there is no whole-chunk duplication.
	//
	// Every birth this chunk produces is owned by THIS chunk (the home chunk of
	// the new cell), so each boundary birth is emitted exactly once across the
	// whole board, even though neighbouring chunks also see the same live cells.
	static HashSet<Coordinate> SimulateChunk(BoardState state, Coordinate chunkKey, HashSet<Coordinate> realCells) {
		var (cx, cy) = chunkKey;
		long minX = cx;
		long maxX = cx + Global.CHUNK_SIZE - 1;
		long minY = cy;
		long maxY = cy + Global.CHUNK_SIZE - 1;

		// Live cells that can affect this chunk = own residents + a 1-cell border
		// of each of the 8 neighbouring chunks facing us. Only cells within 1 of
		// this chunk's bounds matter, so we read just that border.
		var influencers = new HashSet<Coordinate>(realCells);
		CollectHalo(state, chunkKey, minX, maxX, minY, maxY, influencers);

		// Tally: for each influencing live cell, +1 to its 8 neighbours.
		// byte is enough (a cell has at most 8 live neighbours).
		var tally = new Dictionary<Coordinate, byte>();
		foreach (var (x, y) in influencers) {
			for (int dx = -1; dx <= 1; dx++) {
				for (int dy = -1; dy <= 1; dy++) {
					if (dx == 0 && dy == 0) continue;

					// signed-64 wall: skip neighbours that would overflow.
					if (dx > 0 && x > long.MaxValue - dx) continue;
					if (dx < 0 && x < long.MinValue - dx) continue;
					if (dy > 0 && y > long.MaxValue - dy) continue;
					if (dy < 0 && y < long.MinValue - dy) continue;

					var n = (x + dx, y + dy);
					tally[n] = (byte)(tally.GetValueOrDefault(n) + 1);
				}
			}
		}

		// Apply rules, but only for cells OWNED by this chunk (so each cell is
		// decided exactly once, by its home chunk).
		var next = new HashSet<Coordinate>();
		foreach (var (cell, n) in tally) {
			if (cell.x < minX || cell.x > maxX || cell.y < minY || cell.y > maxY)
				continue;

			// n == 3            -> birth or survival
			// n == 2 && alive   -> survival
			if (n == 3 || (n == 2 && realCells.Contains(cell)))
				next.Add(cell);
		}

		return next;
	}


	// Adds the live cells of the 8 neighbouring chunks that lie within 1 cell of
	// this chunk's bounds (its halo) into `into`. Reads RealChunks only.
	static void CollectHalo(BoardState state, Coordinate chunkKey, long minX, long maxX, long minY, long maxY, HashSet<Coordinate> into) {
		int S = Global.CHUNK_SIZE;
		var (cx, cy) = chunkKey;

		// Halo bounds = chunk bounds expanded by 1, clamped to avoid overflow.
		long haloMinX = minX == long.MinValue ? minX : minX - 1;
		long haloMaxX = maxX == long.MaxValue ? maxX : maxX + 1;
		long haloMinY = minY == long.MinValue ? minY : minY - 1;
		long haloMaxY = maxY == long.MaxValue ? maxY : maxY + 1;

		// 8 neighbouring chunk keys.
		ReadOnlySpan<(int dx, int dy)> dirs =
		[
			(-1, 0), (1, 0), (0, -1), (0, 1),
			(-1, -1), (-1, 1), (1, -1), (1, 1),
		];

		foreach (var (dx, dy) in dirs) {
			// Skip neighbour keys that would overflow the int64 chunk grid.
			if (dx < 0 && cx < long.MinValue + S) continue;
			if (dx > 0 && cx > long.MaxValue - S) continue;
			if (dy < 0 && cy < long.MinValue + S) continue;
			if (dy > 0 && cy > long.MaxValue - S) continue;

			var nbrKey = (cx + dx * S, cy + dy * S);
			if (!state.RealChunks.TryGetValue(nbrKey, out var cells)) continue;

			foreach (var c in cells) {
				// Keep only cells adjacent to this chunk (within the 1-cell halo).
				if (c.x >= haloMinX && c.x <= haloMaxX && c.y >= haloMinY && c.y <= haloMaxY)
					into.Add(c);
			}
		}
	}
}
