using Game.Core;
using Coordinate = (long x, long y);

namespace Game.Tests;

public class UnitTest1
{
	public static TheoryData<long, HashSet<Coordinate>, HashSet<Coordinate>> SimulationData => new () {
		// Simple block
		{ 1, [(0,1),(1,0),(1,1)], [(0,0),(0,1),(1,0),(1,1)]},
		{ 100, [(0,1),(1,0),(1,1)], [(0,0),(0,1),(1,0),(1,1)]},
		{ 1, [(0,0),(0,1),(1,0),(1,1)], [(0,0),(0,1),(1,0),(1,1)]},

		// Simple block - cross chunk
		{ 1, [(-1,0),(0,0),(0,1)], [(-1,1),(-1,0),(0,0),(0,1)]},

		
		// Block big value
		{ 1, 
			[(long.MinValue,1),(long.MinValue+1,0),(long.MinValue+1,1)], 
			[(long.MinValue,0),(long.MinValue,1),(long.MinValue+1,0),(long.MinValue+1,1)]
		},
	
		// Blinker
		{ 1, [(0,0),(0,1),(0,2)], [(-1,1),(0,1),(1,1)]},
		{ 2, [(0,0),(0,1),(0,2)], [(0,0),(0,1),(0,2)]},

		// Blinker border
		// . . .			 	. . .	
		// . * .				. . .
		// . * .   >>>	. * *
		// . * .				. . .
		// . . .				. . .
		{ 1, 
			[(long.MinValue,0),(long.MinValue,1),(long.MinValue,2)], 
			[(long.MinValue,1),(long.MinValue+1,1)] 
		},
		{ 2,
			[(long.MinValue,0),(long.MinValue,1),(long.MinValue,2)],
			[]
		},

		// Glider - same shape every 4 steps, translated by (+1,-1) i.e. down-right
		// in this y-up coordinate system.
		{ 0, [(1,2),(2,1),(0,0),(1,0),(2,0)], [(1,2),(2,1),(0,0),(1,0),(2,0)]},
		{ 4, [(1,2),(2,1),(0,0),(1,0),(2,0)], [(1,-1),(2,-1),(2,1),(3,-1),(3,0)]},
		{ 8, [(1,2),(2,1),(0,0),(1,0),(2,0)], [(2,-2),(3,-2),(3,0),(4,-2),(4,-1)]},

		// Glider crossing a chunk boundary (x = CHUNK_SIZE = 64).
		// Start straddling x=62..64 so it walks across the x=64 edge,
		// exercising the halo / cross-chunk neighbour logic.
		{ 4,
			[(63,2),(64,1),(62,0),(63,0),(64,0)],
			[(63,-1),(64,-1),(64,1),(65,-1),(65,0)]
		},

		// Blinker straddling a chunk boundary (vertical, on x=64 edge column).
		// Oscillates with period 2; horizontal phase spans two chunks.
		{ 1, [(64,0),(64,1),(64,2)], [(63,1),(64,1),(65,1)]},
		{ 2, [(64,0),(64,1),(64,2)], [(64,0),(64,1),(64,2)]},
	};


	[Theory]
	[MemberData(nameof(SimulationData))]
	public void SimulateGOL(long step, HashSet<Coordinate> initialActiveCells, HashSet<Coordinate> expectedActiveCells) {
		var actual = GOL_Simulator.Simulate(step, new BoardState(initialActiveCells));
		var expected = new BoardState(expectedActiveCells);		
		Assert.Equal(expected, actual);
	}
}
