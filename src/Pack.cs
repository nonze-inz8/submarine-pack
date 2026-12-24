using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Akula941;

public class Pack
{
	public class Mat
	{
		public string name;

		public Color col;

		public float metal;

		public float smooth;

		public Color emit;

		public int flags;

		public byte[] png;

		public Material mat;
	}

	public class MeshD
	{
		public string name;

		public Vector3[] pos;

		public Vector3[] nrm;

		public Vector2[] uv;

		public List<int> subMat = new List<int>();

		public List<int[]> subIdx = new List<int[]>();

		public Mesh mesh;
	}

	public class Node
	{
		public string name;

		public int parent;

		public Vector3 pos;

		public Quaternion rot;

		public Vector3 scl;

		public int mesh;

		public Dictionary<string, string> props = new Dictionary<string, string>();
	}

	public class Track
	{
		public int node;

		public Vector3[] p;

		public Quaternion[] r;

		public Vector3[] s;
	}

	public class Group
	{
		public string name;

		public List<Node> nodes = new List<Node>();

		public int samples;

		public List<Track> tracks = new List<Track>();
	}

	public List<Mat> mats = new List<Mat>();

	public List<MeshD> meshes = new List<MeshD>();

	public Dictionary<string, Group> groups = new Dictionary<string, Group>();

	private static Shader lit;

	private static int I(BinaryReader r)
	{
		return r.ReadInt32();
	}

	private static float F(BinaryReader r)
	{
		return r.ReadSingle();
	}

	private static string S(BinaryReader r)
	{
		int count = r.ReadInt32();
		return Encoding.UTF8.GetString(r.ReadBytes(count));
	}

	private static Vector3 V3(BinaryReader r)
	{
		return new Vector3(F(r), F(r), F(r));
	}

	private static Quaternion Q(BinaryReader r)
	{
		return new Quaternion(F(r), F(r), F(r), F(r));
	}

	private static unsafe T[] ArrayOf<T>(BinaryReader r,int n) where T:unmanaged {
 if(n<0 || n>30000000)throw new InvalidDataException();
 var a=new T[n]; int bytes=n*sizeof(T),pos=0;
 byte[] block=new byte[Math.Min(bytes,65536)];
 fixed(T* p=a){while(pos<bytes){int read=r.Read(block,0,Math.Min(bytes-pos,block.Length)); if(read<1)throw new EndOfStreamException();System.Runtime.InteropServices.Marshal.Copy(block,0,(IntPtr)((byte*)p+pos),read);pos+=read;}}
 return a;
 }
 public static Pack Load(Stream gz)
	{
		Pack pack = new Pack();
		using GZipStream gZipStream = new GZipStream(gz, CompressionMode.Decompress);
		
		
		
		BinaryReader binaryReader = new BinaryReader(new BufferedStream(gZipStream,131072));
		string text = Encoding.ASCII.GetString(binaryReader.ReadBytes(4));
		if (text != "ATL2")
		{
			throw new Exception("bad pack magic " + text);
		}
		I(binaryReader);
		int num = I(binaryReader);
		for (int i = 0; i < num; i++)
		{
			Mat mat = new Mat
			{
				name = S(binaryReader)
			};
			mat.col = new Color(F(binaryReader), F(binaryReader), F(binaryReader), F(binaryReader));
			mat.metal = F(binaryReader);
			mat.smooth = F(binaryReader);
			mat.emit = new Color(F(binaryReader), F(binaryReader), F(binaryReader));
			mat.flags = I(binaryReader);
			int num2 = I(binaryReader);
			mat.png = ((num2 > 0) ? binaryReader.ReadBytes(num2) : null);
			pack.mats.Add(mat);
		}
		int num3 = I(binaryReader);
		for (int j = 0; j < num3; j++)
		{
			MeshD meshD = new MeshD
			{
				name = S(binaryReader)
			};
			int num4 = I(binaryReader);
			meshD.pos=ArrayOf<Vector3>(binaryReader,num4);
   meshD.nrm=ArrayOf<Vector3>(binaryReader,num4);
   meshD.uv=ArrayOf<Vector2>(binaryReader,num4);
   int num5 = I(binaryReader);
			for (int n = 0; n < num5; n++)
			{
				meshD.subMat.Add(I(binaryReader));
				int num6 = I(binaryReader);
				int[] array=ArrayOf<int>(binaryReader,num6);
    meshD.subIdx.Add(array);
			}
			pack.meshes.Add(meshD);
		}
		int num8 = I(binaryReader);
		for (int num9 = 0; num9 < num8; num9++)
		{
			Group obj = new Group
			{
				name = S(binaryReader)
			};
			int num10 = I(binaryReader);
			for (int num11 = 0; num11 < num10; num11++)
			{
				Node node = new Node
				{
					name = S(binaryReader),
					parent = I(binaryReader),
					pos = V3(binaryReader),
					rot = Q(binaryReader),
					scl = V3(binaryReader),
					mesh = I(binaryReader)
				};
				string[] array2 = S(binaryReader).Split(new char[1] { ';' }, StringSplitOptions.RemoveEmptyEntries);
				foreach (string text2 in array2)
				{
					int num13 = text2.IndexOf('=');
					if (num13 > 0)
					{
						node.props[text2.Substring(0, num13)] = text2.Substring(num13 + 1);
					}
				}
				obj.nodes.Add(node);
			}
			obj.samples = I(binaryReader);
			int num14 = I(binaryReader);
			for (int num15 = 0; num15 < num14; num15++)
			{
				Track track = new Track
				{
					node = I(binaryReader),
					p = new Vector3[obj.samples],
					r = new Quaternion[obj.samples],
					s = new Vector3[obj.samples]
				};
				for (int num16 = 0; num16 < obj.samples; num16++)
				{
					track.p[num16] = V3(binaryReader);
					track.r[num16] = Q(binaryReader);
					track.s[num16] = V3(binaryReader);
				}
				obj.tracks.Add(track);
			}
			pack.groups[obj.name] = obj;
		}
		return pack;
	}

	public Material GetMat(int i)
	{
		Mat mat = mats[i];
		if ((Object)(object)mat.mat != (Object)null)
		{
			return mat.mat;
		}
		if ((Object)(object)lit == (Object)null)
		{
			lit = Shader.Find("Universal Render Pipeline/Lit");
		}
		Material val = new Material(lit)
		{
			name = "ATL_" + mat.name
		};
		Color col = mat.col;
		val.SetColor("_BaseColor", col);
		val.SetColor("_Color", col);
		bool flag = mat.name.ToLower().Contains("glass") || col.a < 0.95f;
		val.SetFloat("_Metallic", 0f);
		val.SetFloat("_EnvironmentReflections", 0f);
		val.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
		if (flag)
		{
			val.SetFloat("_SpecularHighlights", 0f);
			val.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
		}
		val.SetFloat("_Cull", 0f);
		val.SetFloat("_Smoothness", flag ? 0.1f : Mathf.Min(0.3f, mat.smooth * 0.6f));
		if ((mat.flags & 2) != 0 && mat.png != null)
		{
			Texture2D val2 = new Texture2D(2, 2, (TextureFormat)4, true)
			{
				name = mat.name
			};
			ImageConversion.LoadImage(val2, mat.png,true); mat.png=null;
			val.SetTexture("_BaseMap", (Texture)(object)val2);
			val.SetTexture("_MainTex", (Texture)(object)val2);
			val.SetTexture("_EmissionMap", (Texture)(object)val2);
		}
		if (mat.emit.maxColorComponent > 0.01f)
		{
			val.EnableKeyword("_EMISSION");
			val.SetColor("_EmissionColor", mat.emit * 1.5f);
			val.globalIlluminationFlags = (MaterialGlobalIlluminationFlags)0;
		}
		if ((mat.flags & 1) != 0)
		{
			val.SetFloat("_Surface", 1f);
			val.SetFloat("_Blend", 0f);
			val.SetOverrideTag("RenderType", "Transparent");
			val.SetInt("_SrcBlend", 5);
			val.SetInt("_DstBlend", 10);
			val.SetInt("_ZWrite", 0);
			val.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
			val.renderQueue = 3000;
		}
		mat.mat = val;
		return val;
	}

	public Mesh GetMesh(int i)
	{
		MeshD meshD = meshes[i];
		if ((Object)(object)meshD.mesh != (Object)null)
		{
			return meshD.mesh;
		}
		Mesh val = new Mesh
		{
			name = "ATL_" + meshD.name
		};
		if (meshD.pos.Length > 65000)
		{
			val.indexFormat = (IndexFormat)1;
		}
		val.vertices=meshD.pos;val.normals=meshD.nrm;val.uv=meshD.uv;
 val.subMeshCount=meshD.subIdx.Count;
 for(int k=0;k<meshD.subIdx.Count;k++)val.SetTriangles(meshD.subIdx[k],k,false);
 val.RecalculateBounds();val.UploadMeshData(true);
 meshD.pos=null;meshD.nrm=null;meshD.uv=null;meshD.subIdx.Clear();
 meshD.mesh = val;
		return val;
	}

	public Transform[] Build(string group, Transform parent, int layer)
	{
		Group obj = groups[group];
		Transform[] array = new Transform[obj.nodes.Count];
		for (int i = 0; i < obj.nodes.Count; i++)
		{
			GameObject val = new GameObject(obj.nodes[i].name)
			{
				layer = layer
			};
			array[i] = val.transform;
		}
		for (int j = 0; j < obj.nodes.Count; j++)
		{
			Node node = obj.nodes[j];
			array[j].SetParent((node.parent >= 0) ? array[node.parent] : parent, false);
			array[j].localPosition = node.pos;
			array[j].localRotation = node.rot;
			array[j].localScale = node.scl;
			if (node.mesh >= 0)
			{
				MeshD meshD = meshes[node.mesh];
				((Component)array[j]).gameObject.AddComponent<MeshFilter>().sharedMesh = GetMesh(node.mesh);
				MeshRenderer val2 = ((Component)array[j]).gameObject.AddComponent<MeshRenderer>();
				Material[] array2 = new Material[meshD.subMat.Count];
				for (int k = 0; k < array2.Length; k++)
				{
					array2[k] = GetMat(meshD.subMat[k]);
				}
				((Renderer)val2).sharedMaterials = array2;
				((Renderer)val2).shadowCastingMode = (ShadowCastingMode)((!node.name.Contains("Glass") && !node.name.Contains("MFD")) ? 1 : 0);
			}
		}
		return array;
	}

	public Transform BuildSubtree(string group, string rootName, Transform parent, int layer)
	{
		if (!groups.TryGetValue(group, out var value))
		{
			return null;
		}
		int num = value.nodes.FindIndex((Node n) => n.name == rootName);
		if (num < 0)
		{
			return null;
		}
		Dictionary<int, Transform> dictionary = new Dictionary<int, Transform>();
		for (int num2 = 0; num2 < value.nodes.Count; num2++)
		{
			Node node = value.nodes[num2];
			Transform val;
			if (num2 == num)
			{
				val = parent;
			}
			else
			{
				if (node.parent < 0 || !dictionary.TryGetValue(node.parent, out var value2))
				{
					continue;
				}
				val = value2;
			}
			GameObject val2 = new GameObject(node.name)
			{
				layer = layer
			};
			Transform transform = val2.transform;
			transform.SetParent(val, false);
			if (num2 == num)
			{
				transform.localPosition = Vector3.zero;
				transform.localRotation = Quaternion.identity;
			}
			else
			{
				transform.localPosition = node.pos;
				transform.localRotation = node.rot;
			}
			transform.localScale = node.scl;
			dictionary[num2] = transform;
			if (node.mesh >= 0)
			{
				MeshD meshD = meshes[node.mesh];
				val2.AddComponent<MeshFilter>().sharedMesh = GetMesh(node.mesh);
				MeshRenderer val3 = val2.AddComponent<MeshRenderer>();
				Material[] array = new Material[meshD.subMat.Count];
				for (int num3 = 0; num3 < array.Length; num3++)
				{
					array[num3] = GetMat(meshD.subMat[num3]);
				}
				((Renderer)val3).sharedMaterials = array;
			}
		}
		if (!dictionary.TryGetValue(num, out var value3))
		{
			return null;
		}
		return value3;
	}

	public static Bounds LocalBounds(Transform root, Transform space)
	{
		bool flag = false;
		Bounds result = default;
		MeshFilter[] componentsInChildren = ((Component)root).GetComponentsInChildren<MeshFilter>(true);
		foreach (MeshFilter val in componentsInChildren)
		{
			if ((Object)(object)val.sharedMesh == (Object)null)
			{
				continue;
			}
			Bounds bounds = val.sharedMesh.bounds;
			Matrix4x4 val2 = space.worldToLocalMatrix * ((Component)val).transform.localToWorldMatrix;
			for (int j = 0; j < 8; j++)
			{
				Vector3 val3 = bounds.center + Vector3.Scale(bounds.extents, new Vector3((float)(((j & 1) != 0) ? 1 : (-1)), (float)(((j & 2) != 0) ? 1 : (-1)), (float)(((j & 4) != 0) ? 1 : (-1))));
				Vector3 val4 = val2.MultiplyPoint3x4(val3);
				if (!flag)
				{
					result = new Bounds(val4, Vector3.zero);
					flag = true;
				}
				else
				{
					result.Encapsulate(val4);
				}
			}
		}
		return result;
	}

	public static void Combine(Transform root)
	{
		Dictionary<Material, List<CombineInstance>> dictionary = new Dictionary<Material, List<CombineInstance>>();
		Matrix4x4 worldToLocalMatrix = root.worldToLocalMatrix;
		MeshFilter[] componentsInChildren = ((Component)root).GetComponentsInChildren<MeshFilter>(true);
		CombineInstance item;
		foreach (MeshFilter val in componentsInChildren)
		{
			MeshRenderer component = ((Component)val).GetComponent<MeshRenderer>();
			if ((Object)(object)component == (Object)null || (Object)(object)val.sharedMesh == (Object)null)
			{
				continue;
			}
			Material[] sharedMaterials = ((Renderer)component).sharedMaterials;
			for (int j = 0; j < val.sharedMesh.subMeshCount && j < sharedMaterials.Length; j++)
			{
				if (!dictionary.TryGetValue(sharedMaterials[j], out var value))
				{
					value = (dictionary[sharedMaterials[j]] = new List<CombineInstance>());
				}
				List<CombineInstance> list2 = value;
				item = default;
				item.mesh = val.sharedMesh;
				item.subMeshIndex = j;
				item.transform = worldToLocalMatrix * ((Component)val).transform.localToWorldMatrix;
				list2.Add(item);
			}
		}
		if (dictionary.Count == 0)
		{
			return;
		}
		List<CombineInstance> list3 = new List<CombineInstance>();
		List<Material> list4 = new List<Material>();
		foreach (KeyValuePair<Material, List<CombineInstance>> item2 in dictionary)
		{
			Mesh val2 = new Mesh
			{
				indexFormat = (IndexFormat)1
			};
			val2.CombineMeshes(item2.Value.ToArray(), true, true);
			item = default;
			item.mesh = val2;
			item.transform = Matrix4x4.identity;
			list3.Add(item);
			list4.Add(item2.Key);
		}
		Mesh val3 = new Mesh
		{
			name = "ATL_" + ((Object)root).name + "_merged",
			indexFormat = (IndexFormat)1
		};
		val3.CombineMeshes(list3.ToArray(), false, false);
		val3.RecalculateBounds();
		val3.UploadMeshData(false);
		List<GameObject> list5 = new List<GameObject>();
		foreach (Transform item3 in root)
		{
			Transform val4 = item3;
			list5.Add(((Component)val4).gameObject);
		}
		foreach (GameObject item4 in list5)
		{
			Object.DestroyImmediate((Object)(object)item4);
		}
		MeshFilter component2 = ((Component)root).GetComponent<MeshFilter>();
		if ((Object)(object)component2 != (Object)null)
		{
			Object.DestroyImmediate((Object)(object)((Component)root).GetComponent<MeshRenderer>());
		}
		if ((Object)(object)component2 != (Object)null)
		{
			Object.DestroyImmediate((Object)(object)component2);
		}
		((Component)root).gameObject.AddComponent<MeshFilter>().sharedMesh = val3;
		MeshRenderer val5 = ((Component)root).gameObject.AddComponent<MeshRenderer>();
		((Renderer)val5).sharedMaterials = list4.ToArray();
		((Renderer)val5).shadowCastingMode = (ShadowCastingMode)0;
	}

	public static Transform Find(Transform[] t, string name)
	{
		foreach (Transform val in t)
		{
			if ((Object)(object)val != (Object)null && ((Object)val).name == name)
			{
				return val;
			}
		}
		return null;
	}

	public static List<Transform> FindAll(Transform[] t, string prefix)
	{
		List<Transform> list = new List<Transform>();
		foreach (Transform val in t)
		{
			if ((Object)(object)val != (Object)null && ((Object)val).name.StartsWith(prefix))
			{
				list.Add(val);
			}
		}
		list.Sort((Transform a, Transform b) => string.CompareOrdinal(((Object)a).name, ((Object)b).name));
		return list;
	}
}
