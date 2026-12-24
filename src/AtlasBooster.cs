using UnityEngine;using Object=UnityEngine.Object;namespace Akula941;public static class AtlasBooster{static Material smokeMat;
	public static Material SmokeMat()
	{
		if ((Object)(object)smokeMat != (Object)null)
		{
			return smokeMat;
		}
		int num = 64;
		Texture2D val = new Texture2D(num, num, (TextureFormat)4, false)
		{
			wrapMode = (TextureWrapMode)1
		};
		for (int i = 0; i < num; i++)
		{
			for (int j = 0; j < num; j++)
			{
				float num2 = Vector2.Distance(new Vector2((float)j + 0.5f, (float)i + 0.5f), new Vector2((float)num / 2f, (float)num / 2f)) / ((float)num / 2f);
				float num3 = Mathf.Clamp01(1f - num2);
				num3 = num3 * num3 * (3f - 2f * num3);
				val.SetPixel(j, i, new Color(1f, 1f, 1f, num3));
			}
		}
		val.Apply();
		smokeMat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Sprites/Default"))
		{
			name = "ATL_smoke"
		};
		smokeMat.SetTexture("_BaseMap", (Texture)(object)val);
		smokeMat.SetTexture("_MainTex", (Texture)(object)val);
		smokeMat.SetColor("_BaseColor", Color.white);
		smokeMat.SetColor("_Color", Color.white);
		smokeMat.SetFloat("_Surface", 1f);
		smokeMat.SetFloat("_Blend", 0f);
		smokeMat.SetInt("_SrcBlend", 5);
		smokeMat.SetInt("_DstBlend", 10);
		smokeMat.SetInt("_ZWrite", 0);
		smokeMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
		smokeMat.renderQueue = 3100;
		return smokeMat;
	}

}
