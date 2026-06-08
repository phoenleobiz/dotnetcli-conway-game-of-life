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
	};


	[Theory]
	[MemberData(nameof(SimulationData))]
	public void SimulateGOL(long step, HashSet<Coordinate> initialActiveCells, HashSet<Coordinate> expectedActiveCells) {
		var actual = GOL_Simulator.Simulate(step, new BoardState(initialActiveCells));
		var expected = new BoardState(expectedActiveCells);		
		Assert.Equal(expected, actual);
	}
}
