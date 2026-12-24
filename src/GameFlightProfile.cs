using UnityEngine;

namespace Akula941;

// Gameplay presets in Unity scene units.
internal sealed class GameFlightProfile
{
    public readonly string Label;
    public readonly float Crest;
    public readonly float StartSpeed;
    public readonly float CruiseSpeed;
    public readonly float DiveSpeed;

    private GameFlightProfile(string label, float crest, float start, float cruise, float dive)
    {
        Label = label;
        Crest = crest;
        StartSpeed = start;
        CruiseSpeed = cruise;
        DiveSpeed = dive;
    }

    public static GameFlightProfile For(string id, bool ballisticFallback)
    {
        return id switch
        {
            "Zircon" => new("High arc / steep dive", 3900, 340, 1050, 1270),
            "Harpoon" => new("Sea-skimming approach", 23, 245, 285, 315),
            "Oniks" => new("High-low approach", 920, 290, 570, 660),
            "Kalibr_NK" => new("Low approach / terminal sprint", 86, 245, 265, 640),
            "ASROC" => new("Short loft", 570, 220, 310, 330),
            _ when ballisticFallback => new("Ballistic arc", 7800, 300, 870, 1110),
            _ => null
        };
    }
}

internal sealed class GameArc
{
    private readonly GameFlightProfile profile;
    private GlobalPosition destination;
    private float range;
    private float height;
    private float travelled;
    private float speed;
    private float launchAltitude;
    private float touchdownAltitude;
    private bool initialized;
    private bool diving;

    public GameArc(GameFlightProfile profile) => this.profile = profile;

    public void Tick(Missile missile, Rigidbody body, Vector3 bearing, float age)
    {
        float dt = Time.fixedDeltaTime;
        bool hasTarget = missile.targetID.TryGetUnit(out var target) && target && !target.disabled;
        bool tracked = hasTarget && missile.NetworkHQ &&
                       missile.NetworkHQ.TryGetKnownPosition(target, out _);
        if (!initialized)
        {
            initialized = true;
            destination = hasTarget ? target.transform.GlobalPosition()
                : missile.transform.GlobalPosition() + bearing * 8000;
            if (!hasTarget) destination.y = new GlobalPosition(
                new Vector3(0, Datum.LocalSeaY, 0).ToGlobalPosition().AsVector3()).y;
            launchAltitude = missile.transform.GlobalPosition().y;
            touchdownAltitude = destination.y;
            var delta = destination - missile.transform.GlobalPosition();
            range = Mathf.Max(150, Vector3.ProjectOnPlane(delta, Vector3.up).magnitude);
            height = Mathf.Min(profile.Crest, range * .52f);
            speed = Mathf.Max(55, body.linearVelocity.magnitude);
            missile.SetThrottle(0); // Keep stock motor effects and hit logic.
            R.Set(missile, "underwater", false);
        }
        if (hasTarget && missile.NetworkHQ && missile.NetworkHQ.TryGetKnownPosition(target, out var known))
            destination = known;

        Vector3 position = body.position;
        Vector3 targetPosition = destination.ToLocalPosition();
        Vector3 toTarget = targetPosition - position;
        Vector3 flat = Vector3.ProjectOnPlane(toTarget, Vector3.up);
        float remaining = flat.magnitude;
        float progress = Mathf.Clamp01(travelled / range);
        float terminalDistance = Mathf.Clamp(height * .72f, 95, range * .34f);
        diving |= remaining <= terminalDistance || progress >= .94f;
        float requestedSpeed = age < 2.3f
            ? Mathf.Lerp(profile.StartSpeed, profile.CruiseSpeed, age / 2.3f)
            : diving ? profile.DiveSpeed : profile.CruiseSpeed;
        speed = Mathf.MoveTowards(speed, requestedSpeed, (profile.CruiseSpeed * .6f) * dt);

        Vector3 approach;
        if (diving)
        {
            approach = toTarget;
            missile.SetAimpoint(destination, Vector3.zero);
        }
        else
        {
            float ahead = Mathf.Min(.94f, progress + Mathf.Clamp(speed * .45f / range, .008f, .13f));
            float desiredY = Mathf.Lerp(launchAltitude, touchdownAltitude, ahead)
                + height * Mathf.Sin(ahead * Mathf.PI);
            float vertical = desiredY - missile.transform.GlobalPosition().y;
            approach = (remaining > 1 ? flat.normalized : bearing) * Mathf.Max(30, speed * .45f)
                + Vector3.up * vertical;
            if (age < .6f) approach += Vector3.up * (speed * (1 - age / .6f));
        }
        if (approach.sqrMagnitude < .01f) approach = missile.transform.forward;
        Vector3 velocity = approach.normalized * speed;
        body.useGravity = false;
        body.angularVelocity = Vector3.zero;
        body.linearVelocity = velocity;
        body.MoveRotation(Quaternion.LookRotation(velocity, Mathf.Abs(velocity.normalized.y) > .995f
            ? bearing : Vector3.up));
        travelled += Vector3.ProjectOnPlane(velocity, Vector3.up).magnitude * dt;
        if (!missile.IsArmed() && age > .18f) missile.Arm();
        if (!missile.IsTangible() && age > .18f) missile.SetTangible(true);
        // Sweep collisions through the stock Missile routine. End an untargeted run at sea level.
        if (age > 170 || position.y < Datum.LocalSeaY - 2)
            Plugin.Detonate(missile);
    }
}

