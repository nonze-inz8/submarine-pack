using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using NuclearOption.Networking;
using UnityEngine;

namespace Akula941;

public static class AswCombatPatches
{
	private sealed class BulletWaterState
	{
		public bool underwater;
		public bool splashed;
		public float waterTime;
	}

	private static readonly ConditionalWeakTable<BulletSim.Bullet, BulletWaterState> WaterStates =
		new ConditionalWeakTable<BulletSim.Bullet, BulletWaterState>();

	public static void PatchAll(Harmony h)
	{
		try
		{
			MethodInfo aiMi = AccessTools.Method(typeof(CombatAI), "AnalyzeTarget");
			if (aiMi != null)
			{
				h.Patch(aiMi, postfix: new HarmonyMethod(typeof(AswCombatPatches), nameof(AnalyzeTargetPostfix)));
				Plugin.Log.LogInfo("patch: ASW ship AI target filtering & torpedo gun defense");
			}
		}
		catch (Exception ex)
		{
			Plugin.Warn("patch AnalyzeTarget failed: " + ex.Message);
		}

		try
		{
			MethodInfo traceMi = AccessTools.Method(typeof(BulletSim.Bullet), "TrajectoryTrace");
			if (traceMi != null)
			{
				h.Patch(traceMi, prefix: new HarmonyMethod(typeof(AswCombatPatches), nameof(TrajectoryTracePrefix)));
				Plugin.Log.LogInfo("patch: bullet water penetration enabled");
			}
		}
		catch (Exception ex)
		{
			Plugin.Warn("patch TrajectoryTrace failed: " + ex.Message);
		}

		try
		{
			MethodInfo cmMi = AccessTools.Method(typeof(Aircraft), "Countermeasures", new[] { typeof(bool), typeof(byte?) });
			if (cmMi != null)
			{
				h.Patch(cmMi, prefix: new HarmonyMethod(typeof(AswCombatPatches), nameof(SubCountermeasuresPrefix)));
				Plugin.Log.LogInfo("patch: submarine countermeasure override enabled");
			}
		}
		catch (Exception ex)
		{
			Plugin.Warn("patch Countermeasures failed: " + ex.Message);
		}

		try
		{
			MethodInfo sfuMi = AccessTools.Method(typeof(Missile), "ServerFixedUpdate");
			if (sfuMi != null)
			{
				h.Patch(sfuMi, prefix: new HarmonyMethod(typeof(AswCombatPatches), nameof(AswServerFixedUpdatePrefix)));
				Plugin.Log.LogInfo("patch: ASW ordnance ServerFixedUpdate isolation enabled");
			}
			MethodInfo fuMi = AccessTools.Method(typeof(Missile), "FixedUpdate");
			if (fuMi != null)
			{
				h.Patch(fuMi, prefix: new HarmonyMethod(typeof(AswCombatPatches), nameof(AswServerFixedUpdatePrefix)));
				Plugin.Log.LogInfo("patch: ASW ordnance FixedUpdate isolation enabled");
			}
			MethodInfo dcMi = AccessTools.Method(typeof(Missile), "DetectCollisions");
			if (dcMi != null)
			{
				h.Patch(dcMi, prefix: new HarmonyMethod(typeof(AswCombatPatches), nameof(AswCollisionBlockPrefix)));
				Plugin.Log.LogInfo("patch: ASW water/flight collision immunity enabled");
			}
			MethodInfo ocMi = AccessTools.Method(typeof(Missile), "OnCollisionEnter", new[] { typeof(Collision) });
			if (ocMi != null)
			{
				h.Patch(ocMi, prefix: new HarmonyMethod(typeof(AswCombatPatches), nameof(AswCollisionBlockPrefix)));
			}
		}
		catch (Exception ex)
		{
			Plugin.Warn("patch ASW FixedUpdate failed: " + ex.Message);
		}
	}

	private static bool AswCollisionBlockPrefix(Missile __instance)
	{
		if (__instance == null) return true;
		if (__instance.TryGetComponent<AswRound>(out var ar) && !ar.Splashed) return false;
		if (__instance.GetComponent<AswDepthBomb>() != null) return false;
		if (__instance.GetComponent<AswSonobuoy>() != null) return false;
		if (__instance.TryGetComponent<FleetRound>(out var fr) && fr.kind == RoundKind.RocketTorpedo && !fr.SplashedTorp) return false;
		return true;
	}

	private static bool AswServerFixedUpdatePrefix(Missile __instance)
	{
		if (__instance != null
			&& (__instance.GetComponent<AswRound>() != null
				|| __instance.GetComponent<AswDepthBomb>() != null
				|| __instance.GetComponent<AswSonobuoy>() != null
				|| __instance.GetComponent<MirvRvMissile>() != null))
		{
			return false;
		}
		return true;
	}

	private static bool SubCountermeasuresPrefix(Aircraft __instance, bool active, byte? index)
	{
		if (__instance != null && __instance.GetComponent<SubController>() != null)
		{
			// SubDefense handles acoustic decoys & anti-torpedo torpedoes on hold
			return false;
		}
		return true;
	}

	private static void AnalyzeTargetPostfix(
		WeaponStation weaponStation,
		Unit analyzer,
		TrackingInfo trackingInfo,
		ref OpportunityThreat __result)
	{
		try
		{
			if (weaponStation == null || weaponStation.WeaponInfo == null || analyzer == null || trackingInfo == null)
			{
				return;
			}
			if (!trackingInfo.TryGetUnit(out Unit target) || target == null || target.disabled)
			{
				return;
			}
			if (analyzer.NetworkHQ != null && target.NetworkHQ == analyzer.NetworkHQ)
			{
				return;
			}

			// LV-17: Only treat a unit as an active torpedo if its Torpedo component is ENABLED!
			bool targetIsTorp = target.TryGetComponent<Torpedo>(out var torp) && torp.enabled;
			bool targetIsSub = target.TryGetComponent<SubController>(out var sub);
			bool submergedSub = targetIsSub && sub.DeckDepth > 1.5f;

			if (!targetIsTorp && !submergedSub)
			{
				return;
			}

			WeaponInfo wi = weaponStation.WeaponInfo;
			bool isAsw = AswWeapons.IsAswWeapon(wi);

			if (!isAsw && !wi.gun)
			{
				// Never waste anti-air / RAM-45 / SAM / surface missiles on underwater torpedoes or submerged subs
				__result = new OpportunityThreat(0f, 0f);
				return;
			}

			float dist = Vector3.Distance(analyzer.transform.position, target.transform.position);
			float maxR = wi.targetRequirements.maxRange;

			if (wi.gun)
			{
				if (dist > maxR * 1.05f)
				{
					return;
				}
				if (targetIsTorp)
				{
					// Prioritize guns/CIWS against incoming torpedoes
					Vector3 toMe = analyzer.transform.position - target.transform.position;
					bool incoming = toMe.sqrMagnitude < 1f || Vector3.Dot(target.transform.forward, toMe.normalized) > 0.3f;
					if (incoming || dist < 1200f)
					{
						__result = new OpportunityThreat(
							Mathf.Max(__result.opportunity, 0.72f),
							Mathf.Max(__result.threat, 0.92f));
					}
				}
				else if (targetIsSub && sub.DeckDepth < 14f)
				{
					__result = new OpportunityThreat(
						Mathf.Max(__result.opportunity, 0.45f),
						Mathf.Max(__result.threat, 0.4f));
				}
				else
				{
					__result = new OpportunityThreat(0f, 0f);
				}
			}
			else if (isAsw)
			{
				if (dist <= maxR * 1.1f)
				{
					__result = new OpportunityThreat(
						Mathf.Max(__result.opportunity, 0.92f),
						Mathf.Max(__result.threat, targetIsTorp ? 1.0f : 0.78f));
				}
			}
		}
		catch
		{
		}
	}

	private static bool TrajectoryTracePrefix(
		BulletSim.Bullet __instance,
		Transform muzzle,
		WeaponInfo info,
		Unit owner,
		ParticleEffectManager.PrefabEffect[] impactEffects,
		float tracerSize,
		bool visualOnly,
		float deltaTime,
		bool hasCamera,
		GlobalPosition cameraPos,
		Vector3 cameraVelocity,
		float cameraFov,
		bool hasTargetPos,
		GlobalPosition targetPos)
	{
		if (__instance == null || !__instance.active || info == null)
		{
			return true;
		}
		// Only intercept bullets that are underwater or about to enter water
		GlobalPosition curG = (muzzle != null) ? muzzle.position.ToGlobalPosition() : __instance.position;
		GlobalPosition nextG = curG + __instance.velocity * deltaTime;
		if (curG.y >= 0.05f && nextG.y >= 0.0f)
		{
			return true;
		}

		var st = WaterStates.GetOrCreateValue(__instance);
		float seaY = Datum.LocalSeaY;
		Vector3 startLocal = (muzzle != null) ? muzzle.position : curG.ToLocalPosition();
		if (muzzle != null)
		{
			__instance.position = muzzle.position.ToGlobalPosition();
		}

		if (!st.splashed && nextG.y <= 0f)
		{
			st.splashed = true;
			st.underwater = true;
			float denom = Mathf.Abs(__instance.velocity.y * deltaTime);
			float frac = (denom > 0.001f) ? Mathf.Clamp01((curG.y) / denom) : 0f;
			Vector3 splashPos = Vector3.Lerp(startLocal, startLocal + __instance.velocity * deltaTime, frac);
			splashPos.y = seaY;
			if (impactEffects != null && impactEffects.Length > 3 && impactEffects[3] != null)
			{
				Vector3 flatVel = new Vector3(__instance.velocity.x, 0f, __instance.velocity.z);
				if (flatVel.sqrMagnitude < 0.01f) flatVel = Vector3.forward;
				impactEffects[3].Play(splashPos, Quaternion.LookRotation(flatVel, Vector3.up));
			}
			// Initial water surface impact speed loss
			__instance.velocity *= 0.86f;
		}

		st.underwater = true;
		st.waterTime += deltaTime;

		// Realistic hydrodynamic deceleration: heavier/higher-caliber AP rounds retain energy slightly longer
		float dragK = Mathf.Clamp(4.2f - info.pierceDamage * 0.015f, 1.8f, 5.5f);
		__instance.velocity *= Mathf.Exp(-dragK * deltaTime);
		__instance.velocity.y -= 3.5f * deltaTime;
		__instance.destructTimer -= deltaTime;

		float speed = __instance.velocity.magnitude;
		float rayLen = Mathf.Max(0.1f, speed * 1.35f * deltaTime);
		Vector3 dir = (speed > 0.001f) ? (__instance.velocity / speed) : Vector3.down;

		RaycastHit[] hits = Physics.RaycastAll(startLocal, dir, rayLen, ~(int)PhysicsLayers.ExclusionZonesMask, QueryTriggerInteraction.Ignore);
		RaycastHit bestHit = default;
		float bestDist = float.MaxValue;
		bool foundHit = false;
		for (int i = 0; i < hits.Length; i++)
		{
			RaycastHit h = hits[i];
			if (!h.collider || h.collider.sharedMaterial == GameAssets.i.WaterMaterial)
			{
				continue;
			}
			if (owner != null && h.collider.transform.IsChildOf(owner.transform))
			{
				continue;
			}
			if (h.distance < bestDist)
			{
				bestDist = h.distance;
				bestHit = h;
				foundHit = true;
			}
		}

		if (foundHit)
		{
			__instance.impacted = true;
			__instance.position = bestHit.point.ToGlobalPosition() - dir * 0.05f;
			IDamageable dmg = bestHit.collider.gameObject.GetComponent<IDamageable>()
				?? bestHit.collider.gameObject.GetComponentInParent<IDamageable>();
			if (dmg != null && !visualOnly)
			{
				Unit unit = dmg.GetUnit();
				float mv2 = Mathf.Max(1f, info.muzzleVelocity * info.muzzleVelocity);
				float scaledPierce = info.pierceDamage * (__instance.velocity.sqrMagnitude / mv2);
				if (unit != null)
				{
					Vector3 relPos = unit.transform.InverseTransformPoint(bestHit.point - dir * 0.05f);
					if (owner != null)
					{
						owner.RegisterHit(unit, relPos, __instance.velocity, info);
					}
					if (unit.TryGetComponent<Torpedo>(out var hitTorp))
					{
						if (__instance.explosive || scaledPierce >= 12f || info.blastDamage >= 8f)
						{
							hitTorp.ManualDetonate();
						}
					}
					if (unit.TryGetComponent<SubDamage>(out var sd))
					{
						sd.NotifyHit(bestHit.point, scaledPierce + info.blastDamage * 0.5f, false);
					}
				}
				else
				{
					dmg.TakeDamage(scaledPierce, info.blastDamage, 1f, 0f, 0f, owner ? owner.persistentID : PersistentID.None);
				}
			}

			if (__instance.explosive)
			{
				// LV-02: Only server / non-visual simulation may deal explosion damage!
				if (!visualOnly && NetworkManagerNuclearOption.i && NetworkManagerNuclearOption.i.Server.Active)
				{
					DamageEffects.BlastFrag(info.blastDamage, bestHit.point, owner ? owner.persistentID : PersistentID.None, PersistentID.None);
					SubDamage.ApplyUnderwaterBlast(bestHit.point, 8f, info.blastDamage, false, owner);
				}
				if (impactEffects != null && impactEffects.Length > 4 && impactEffects[4] != null)
				{
					impactEffects[4].Play(bestHit.point, Quaternion.LookRotation(dir));
				}
			}
			__instance.active = false;
			return false;
		}

		// Explosive shells detonate underwater once decelerated or deep enough
		if (__instance.explosive && (speed < 75f || __instance.position.y < -12f))
		{
			Vector3 posLocal = __instance.position.ToLocalPosition();
			// LV-02: Only server / non-visual simulation may deal explosion damage!
			if (!visualOnly && NetworkManagerNuclearOption.i && NetworkManagerNuclearOption.i.Server.Active)
			{
				DamageEffects.BlastFrag(info.blastDamage, posLocal, owner ? owner.persistentID : PersistentID.None, PersistentID.None);
				SubDamage.ApplyUnderwaterBlast(posLocal, 10f, info.blastDamage, false, owner);
			}
			if (impactEffects != null && impactEffects.Length > 4 && impactEffects[4] != null)
			{
				impactEffects[4].Play(posLocal, Quaternion.LookRotation(dir));
			}
			__instance.active = false;
			return false;
		}

		if (speed < 25f || __instance.position.y < -28f || st.waterTime > 1.5f || __instance.destructTimer <= 0f)
		{
			__instance.active = false;
			return false;
		}

		if (__instance.tracer != null && hasCamera)
		{
			float num2 = Mathf.Sqrt(FastMath.Distance(__instance.position, cameraPos));
			float num3 = tracerSize * 0.45f + num2 * 0.002f * cameraFov;
			__instance.tracer.transform.position = __instance.position.ToLocalPosition();
			float mag = (__instance.velocity - cameraVelocity).magnitude;
			__instance.tracer.transform.localScale = new Vector3(num3, num3, Mathf.Max(0.2f, mag * deltaTime));
			if (mag > 0.1f)
			{
				__instance.tracer.transform.rotation = Quaternion.LookRotation(__instance.velocity - cameraVelocity);
			}
		}

		__instance.position += __instance.velocity * deltaTime;
		return false;
	}
}
