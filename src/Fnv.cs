using System.Collections.Generic;

namespace Akula941;

public static class Fnv
{
	public static int Hash(string s, HashSet<int> used)
	{
		int num = -2128831035;
		foreach (char c in s)
		{
			num ^= c;
			num *= 16777619;
		}
		num &= 0x7FFFFFFF;
		if (num == 0)
		{
			num = 1;
		}
		for (; used.Contains(num); num++)
		{
		}
		used.Add(num);
		return num;
	}
}
