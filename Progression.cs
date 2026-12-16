using System;

namespace SaturdayTrick;

internal sealed class Progression
{
	private static readonly int[] GuestSteps = new int[12]
	{
		6, 12, 18, 36, 42, 48, 66, 72, 78, 108,
		138, 168
	};

	private static readonly int[] Regular = new int[19]
	{
		30, 33, 37, 41, 45, 50, 54, 59, 64, 69,
		75, 80, 86, 92, 98, 105, 111, 118, 125
	};

	private static readonly int[] Hard = new int[19]
	{
		33, 38, 44, 50, 57, 64, 71, 79, 87, 96,
		105, 114, 124, 134, 145, 156, 167, 179, 191
	};

	public const int LevelCap = 20;

	private readonly int[] thresholds = new int[21];

	private readonly int halves;

	public string Mode { get; }

	public string Title { get; }

	public int MaxXP => thresholds[20];

	public int LastStep => GuestSteps.Length - 1;

	public Progression(string id)
	{
		switch (id)
		{
		case "cozy":
			Mode = id;
			Title = Loc.T("漫天要价");
			halves = 1;
			break;
		case "hard":
			Mode = id;
			Title = Loc.T("微薄利润");
			halves = 3;
			break;
		case "challenge":
			Mode = id;
			Title = Loc.T("赤字连连");
			halves = 4;
			break;
		case "normal":
			Mode = id;
			Title = Loc.T("加价销售");
			halves = 2;
			break;
		default:
			Mode = "custom";
			Title = Loc.T("自定义");
			halves = 2;
			break;
		}
		int[] array = ((halves >= 3) ? Hard : Regular);
		int num = ((halves == 1) ? 9 : ((halves == 4) ? 11 : 10));
		for (int i = 2; i <= 20; i++)
		{
			thresholds[i] = thresholds[i - 1] + (array[i - 2] * num + 5) / 10;
		}
	}

	public int Threshold(int level)
	{
		return thresholds[level];
	}

	public int GuestCap(int step)
	{
		return GuestSteps[Math.Min(LastStep, Math.Max(0, step))] * halves / 2;
	}

	public int LevelAt(int xp)
	{
		int i;
		for (i = 1; i < 20 && xp >= thresholds[i + 1]; i++)
		{
		}
		return i;
	}
}
