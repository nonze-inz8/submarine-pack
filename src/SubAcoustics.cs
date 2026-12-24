using System;
using System.Collections.Generic;
using NuclearOption.Networking;
using UnityEngine;

namespace Akula941;

public class SubAcoustics : MonoBehaviour
{
	public static readonly List<SubAcoustics> All = new List<SubAcoustics>();

	[NonSerialized]
	public SubController sub;

	public float NoisePercent { get; private set; }
	public float DetectRangeMeters { get; private set; } = 1000f;
	public float transientRange;
	public float transientUntil;
	public string transientLabel = "";
	public float satRevealUntil;

	public float sonarDetectedUntil;
	public string detectReason = "";

	public bool IsSonarDetected => Time.time < sonarDetectedUntil;
	public bool IsRadarExposed => (sub != null && sub.DeckDepth <= 2f) || Time.time < satRevealUntil;
	public bool IsTransientActive => Time.time < transientUntil;

	private void Awake()
	{
		sub = GetComponent<SubController>();
	}

	private void OnEnable()
	{
		if (!All.Contains(this))
		{
			All.Add(this);
		}
	}

	private void OnDisable()
	{
		All.Remove(this);
	}

	public void NotifyTorpedoLaunch()
	{
		float t = Time.time;
		transientRange = Mathf.Max(Time.time < transientUntil ? transientRange : 0f, 6500f);
		transientUntil = Mathf.Max(transientUntil, t + 22f);
		transientLabel = "TORPEDO LAUNCH";
		NoisePercent = 100f;
		DetectRangeMeters = Mathf.Max(DetectRangeMeters, transientRange);
	}

	public void NotifyMissileLaunch(bool underwaterSlbm)
	{
		float t = Time.time;
		transientRange = Mathf.Max(Time.time < transientUntil ? transientRange : 0f, 16000f);
		transientUntil = Mathf.Max(transientUntil, t + 40f);
		transientLabel = underwaterSlbm ? "SLBM LAUNCH" : "MISSILE LAUNCH";
		// Brief launch-plume / satellite reveal so distant firing still exposes the launch point for 18 s
		satRevealUntil = Mathf.Max(satRevealUntil, t + 18f);
		NoisePercent = 100f;
		DetectRangeMeters = Mathf.Max(DetectRangeMeters, transientRange);
	}

	public void MarkDetected(string reason, float memorySeconds = 10f)
	{
		float t = Time.time;
		sonarDetectedUntil = Mathf.Max(sonarDetectedUntil, t + memorySeconds);
		// Prioritize higher-urgency labels
		if (reason == "LAUNCH" || string.IsNullOrEmpty(detectReason) || t >= sonarDetectedUntil - memorySeconds + 0.1f)
		{
			detectReason = reason;
		}
	}

	public void UpdateSignature()
	{
		if (sub == null)
		{
			sub = GetComponent<SubController>();
		}
		if (sub == null || sub.Profile == null)
		{
			return;
		}

		float maxSpd = Mathf.Max(1f, sub.Submerged ? sub.Profile.submerged : sub.Profile.surface);
		float spdFrac = Mathf.Clamp01(Mathf.Abs(sub.Speed) / maxSpd);
		float thr = Mathf.Max(Mathf.Abs(sub.throttleCmd), spdFrac);

		float baseMoveRange;
		float noise;
		if (thr <= 0.30f)
		{
			baseMoveRange = 1000f;
			noise = Mathf.Lerp(10f, 25f, thr / 0.30f);
		}
		else if (thr <= 0.70f)
		{
			float f = (thr - 0.30f) / 0.40f;
			baseMoveRange = Mathf.Lerp(1000f, 2500f, f);
			noise = Mathf.Lerp(25f, 60f, f);
		}
		else
		{
			float f = Mathf.Clamp01((thr - 0.70f) / 0.30f);
			baseMoveRange = Mathf.Lerp(2500f, 5000f, f);
			noise = Mathf.Lerp(60f, 95f, f);
		}

		float damageBonus = 0f;
		if (sub.damage != null && (sub.damage.BreachCount > 0 || sub.damage.floodLevel > 0.05f))
		{
			damageBonus = 1500f + Mathf.Clamp01(sub.damage.floodLevel) * 1000f;
			noise = Mathf.Min(100f, noise + 25f);
		}

		float effRange = baseMoveRange + damageBonus;
		if (Time.time < transientUntil)
		{
			effRange = Mathf.Max(effRange, transientRange);
			noise = 100f;
		}
		else
		{
			transientRange = 0f;
			transientLabel = "";
		}

		DetectRangeMeters = effRange;
		NoisePercent = Mathf.Clamp(noise, 0f, 100f);

		if (Time.time >= sonarDetectedUntil)
		{
			detectReason = "";
		}
	}

	public string GetHudStatusBadge(out Color color)
	{
		if (sub != null && sub.DeckDepth <= 2f)
		{
			color = new Color(1f, 0.32f, 0.25f);
			return "SURFACED — RADAR";
		}
		if (Time.time < satRevealUntil)
		{
			color = new Color(1f, 0.32f, 0.25f);
			return "LAUNCH REVEAL";
		}
		if (IsSonarDetected)
		{
			color = new Color(1f, 0.32f, 0.25f);
			return detectReason == "BUOY" ? "BUOY DETECTED" : (detectReason == "LAUNCH" ? "LAUNCH DETECTED" : "SONAR DETECTED");
		}
		if (sub != null && sub.DeckDepth <= 12f)
		{
			color = new Color(1f, 0.69f, 0.22f);
			return "PERISCOPE";
		}
		color = new Color(0.42f, 1f, 0.64f);
		return "STEALTH";
	}
}

public class SonarManager : MonoBehaviour
{
	private float nextScan;

	private void Update()
	{
		if (Time.time < nextScan)
		{
			return;
		}
		nextScan = Time.time + 1.5f;

		if (SubAcoustics.All.Count == 0)
		{
			return;
		}

		var nm = NetworkManagerNuclearOption.i;
		bool isServer = nm != null && nm.Server.Active;

		// Always update local signatures so player HUD stays live on clients too
		for (int i = SubAcoustics.All.Count - 1; i >= 0; i--)
		{
			SubAcoustics sa = SubAcoustics.All[i];
			if (!sa)
			{
				SubAcoustics.All.RemoveAt(i);
				continue;
			}
			if (sa.sub == null || sa.sub.Preview)
			{
				continue;
			}
			sa.UpdateSignature();
		}

		var allHQs = FactionRegistry.GetAllHQs();
		if (allHQs == null || allHQs.Count == 0)
		{
			return;
		}

		for (int i = 0; i < SubAcoustics.All.Count; i++)
		{
			SubAcoustics sa = SubAcoustics.All[i];
			if (!sa || sa.sub == null || sa.sub.Preview || sa.sub.aircraft == null || sa.sub.aircraft.disabled)
			{
				continue;
			}
			if (!isServer && !sa.sub.aircraft.LocalSim)
			{
				continue;
			}

			Unit subUnit = sa.sub.aircraft;
			FactionHQ ownHQ = subUnit.NetworkHQ;
			Vector3 subPos = subUnit.transform.position;
			float detectRange = sa.DetectRangeMeters;

			foreach (FactionHQ enemyHQ in allHQs)
			{
				if (enemyHQ == null || enemyHQ == ownHQ)
				{
					continue;
				}

				bool spotted = false;
				string reason = "";

				// 1. Brief satellite / launch-plume cue on missile launch
				if (Time.time < sa.satRevealUntil)
				{
					spotted = true;
					reason = "LAUNCH";
				}

				// 2. Enemy surface ship passive/active hull sonar (1 km quiet -> 5 km cavitation -> 6.5/16 km launch)
				if (!spotted && enemyHQ.factionUnits != null)
				{
					int uCount = enemyHQ.factionUnits.Count;
					for (int u = 0; u < uCount; u++)
					{
						if (!enemyHQ.factionUnits[u].TryGetUnit(out Unit ship) || !ship || ship.disabled || !(ship is Ship))
						{
							continue;
						}
						float d = Vector3.Distance(ship.transform.position, subPos);
						if (d <= detectRange)
						{
							spotted = true;
							reason = sa.IsTransientActive ? "LAUNCH" : "SONAR";
							break;
						}
					}
				}

				// 3. Enemy submarine passive sonar (hears noisy subs & launches slightly better than surface ships)
				if (!spotted)
				{
					float subHearRange = Mathf.Max(1500f, detectRange * 1.15f);
					for (int j = 0; j < SubAcoustics.All.Count; j++)
					{
						SubAcoustics other = SubAcoustics.All[j];
						if (!other || other == sa || other.sub == null || other.sub.Preview || other.sub.aircraft == null || other.sub.aircraft.disabled)
						{
							continue;
						}
						if (other.sub.aircraft.NetworkHQ != enemyHQ)
						{
							continue;
						}
						float d = Vector3.Distance(other.transform.position, subPos);
						if (d <= subHearRange)
						{
							spotted = true;
							reason = sa.IsTransientActive ? "LAUNCH" : "SONAR";
							break;
						}
					}
				}

				if (spotted)
				{
					ReportToHQ(enemyHQ, subUnit);
					sa.MarkDetected(reason, 10f);
				}
			}
		}
	}

	public static void ReportToHQ(FactionHQ hq, Unit target)
	{
		try
		{
			if (hq != null && target != null && !target.disabled)
			{
				hq.CmdUpdateTrackingInfo(target.persistentID);
			}
		}
		catch (Exception ex)
		{
			Plugin.WarnOnce("SonarManager ReportToHQ: " + ex.Message);
		}
	}
}
