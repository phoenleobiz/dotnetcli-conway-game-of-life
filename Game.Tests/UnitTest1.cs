using Game.Core;

namespace Game.Tests;

public class UnitTest1
{
	[Fact]
	public void EqualityTest() {
		var expected = 1;
		var actual = 2;

		Assert.Equal(expected, actual);
	}


	[Fact]
	public void CoreLibTest() {
		var expected = 4;
		
		var sim = new GOL_Simulator();
		var actual = sim.DoSomething(1, 2);

		Assert.Equal(expected, actual);
	}
}
