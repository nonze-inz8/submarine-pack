using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Akula941;

public static class Sfx
{
	private static Dictionary<string, AudioClip> clips;

	public static AudioClip Get(string name)
	{
		if (clips == null)
		{
			Load();
		}
		if (!clips.TryGetValue(name, out var value))
		{
			return null;
		}
		return value;
	}

	private static void Load()
	{
		clips = new Dictionary<string, AudioClip>();
		try
		{
			using (Stream stream = typeof(Plugin).Assembly.GetManifestResourceStream("Akula941.ak_sfx.bin.gz"))
			{
				if (stream == null)
				{
					Plugin.Warn("own sounds missing");
					return;
				}
				using GZipStream gZipStream = new GZipStream(stream, CompressionMode.Decompress);
				using MemoryStream memoryStream = new MemoryStream();
				gZipStream.CopyTo(memoryStream);
				memoryStream.Position = 0L;
				BinaryReader binaryReader = new BinaryReader(memoryStream);
				if (Encoding.ASCII.GetString(binaryReader.ReadBytes(4)) != "ATS1")
				{
					Plugin.Warn("bad sound pack");
					return;
				}
				int num = binaryReader.ReadInt32();
				for (int i = 0; i < num; i++)
				{
					string text = Encoding.UTF8.GetString(binaryReader.ReadBytes(binaryReader.ReadInt32()));
					int num2 = binaryReader.ReadInt32();
					int num3 = binaryReader.ReadInt32();
					byte[] array = binaryReader.ReadBytes(num3 * 2);
					float[] array2 = new float[num3];
					for (int j = 0; j < num3; j++)
					{
						array2[j] = (float)(short)(array[2 * j] | (array[2 * j + 1] << 8)) / 32768f;
					}
					AudioClip val = AudioClip.Create("ATL_" + text, num3, 1, num2, false);
					val.SetData(array2, 0);
					((Object)val).hideFlags = (HideFlags)32;
					clips[text] = val;
				}
			}
			Plugin.Log.LogInfo((object)$"own sounds: {clips.Count} clips");
		}
		catch (Exception ex)
		{
			Plugin.Warn("own sounds: " + ex.Message);
		}
	}
}
