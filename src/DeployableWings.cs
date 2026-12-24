using UnityEngine;
using Object = UnityEngine.Object;

namespace Akula941;

public class DeployableWings : MonoBehaviour
{
	public Transform[] wingPivots;

	public Quaternion[] foldedRot;

	public Quaternion[] openRot;

	public Transform bellyIntake;

	public Vector3 intakeClosedPos;

	public Vector3 intakeOpenPos;

	public Transform pusherProp;

	public float deployDelay = 0.75f;

	public float deployDuration = 0.65f;

	public float propRpm = 2400f;

	private float t;

	private bool lockedSoundPlayed;

	private void OnEnable()
	{
		t = 0f;
		lockedSoundPlayed = false;
		if (wingPivots != null && foldedRot != null)
		{
			int count = Mathf.Min(wingPivots.Length, foldedRot.Length);
			for (int i = 0; i < count; i++)
			{
				if ((Object)(object)wingPivots[i] != (Object)null)
				{
					wingPivots[i].localRotation = foldedRot[i];
				}
			}
		}
		if ((Object)(object)bellyIntake != (Object)null)
		{
			bellyIntake.localPosition = intakeClosedPos;
		}
	}

	private void Update()
	{
		float dt = Time.deltaTime;
		t += dt;

		float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - deployDelay) / Mathf.Max(0.05f, deployDuration)));
		if (wingPivots != null && foldedRot != null && openRot != null)
		{
			int count = Mathf.Min(wingPivots.Length, Mathf.Min(foldedRot.Length, openRot.Length));
			for (int i = 0; i < count; i++)
			{
				if ((Object)(object)wingPivots[i] != (Object)null)
				{
					wingPivots[i].localRotation = Quaternion.Slerp(foldedRot[i], openRot[i], u);
				}
			}
		}

		if ((Object)(object)bellyIntake != (Object)null)
		{
			bellyIntake.localPosition = Vector3.Lerp(intakeClosedPos, intakeOpenPos, u);
		}

		if (u >= 0.99f && !lockedSoundPlayed)
		{
			lockedSoundPlayed = true;
			try
			{
				AudioClip clip = Plugin.Clip("hydraulic_stop_clunk");
				if ((Object)(object)clip != (Object)null)
				{
					AudioSource src = ((Component)this).gameObject.AddComponent<AudioSource>();
					Plugin.Route(src);
					src.clip = clip;
					src.spatialBlend = 1f;
					src.minDistance = 20f;
					src.maxDistance = 1200f;
					src.volume = 0.35f;
					src.Play();
				}
			}
			catch
			{
			}
		}

		if ((Object)(object)pusherProp != (Object)null)
		{
			pusherProp.Rotate(0f, 0f, propRpm * 6f * dt, Space.Self);
		}
	}
}
