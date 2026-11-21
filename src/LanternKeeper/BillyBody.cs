using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;

namespace LanternKeeper;

/// Loads billy.glb (from the mod's folder) once and keeps it as a hidden template that each Billy copies.
internal static class BillyModel
{
    internal const string FileName = "billy.glb";
    private static GameObject _template;
    private static bool _tried;

    internal static string FindFile()
    {
        string dir = Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
        string path = Path.Combine(dir, FileName);
        if (File.Exists(path)) return path;
        foreach (string f in Directory.GetFiles(dir, "*.glb")) return f;
        return null;
    }

    internal static GameObject Template
    {
        get
        {
            if (_template || _tried) return _template;
            _tried = true;
            string path = FindFile();
            if (path == null)
            {
                Plugin.Log.LogInfo($"No {FileName} in the mod's folder, so Billy has the built-in look.");
                return null;
            }
            var holder = new GameObject("Billy Model");
            holder.transform.SetParent(PrefabHolder.Root, false);
            try
            {
                var sw = Stopwatch.StartNew();
                GlbLoader.Load(path, holder.transform);
                _template = holder;
                Plugin.Log.LogInfo($"Billy's model loaded from {Path.GetFileName(path)} in {sw.ElapsedMilliseconds} ms.");
            }
            catch (System.Exception e)
            {
                Object.Destroy(holder);
                Plugin.Log.LogError($"Couldn't load {path}, so Billy has the built-in look: {e}");
            }
            return _template;
        }
    }
}

/// Billy from billy.glb: a big dark head with two glowing eyes, standing on six tentacles behind his counter.
/// In the file the tentacles stand in a row in front of his face, pointing up (a rig layout, not a pose),
/// so they're placed here under his head, reaching down to the floor. Bones are found by that file's names.
internal class BillyBody : KeeperBody
{
    private const float HeadWidth = 0.8f;    // m, at Size 1
    private const float HeadBottom = 1.05f;  // m above the floor, at Size 1
    private const float WaveTime = 2.4f, OfferTime = 2.8f;

    // Extra bend per tentacle segment (degrees, outwards): the ends curl out like feet.
    private static readonly float[] Curl = { 0f, 0f, 0f, 1f, 2f, 4f, 6f, 9f, 12f };

    private class Leg
    {
        public Transform Base;
        public Transform[] Segs;
        public Vector3 BaseLocalPos;
        public Quaternion BaseRest;
        public Quaternion[] SegRest;
        public Vector3 ChainLocal;  // the tentacle's direction in its base bone's own space
        public Vector3 TipLocal;    // the tip, in the last segment's own space
        public Vector3 Out, Axis;   // outwards, and the axis its curl turns around (Billy's space)
        public float Tilt;          // degrees out from straight down, so the tip reaches the floor
        public float Phase;
    }

    private Transform _root;   // Billy's own transform: on the floor, +Z towards the customer
    private Transform _head;
    private Quaternion _headRest;
    private Vector3 _headRestPos, _headCenter; // the centre in the head bone's parent space
    private Quaternion _headLook = Quaternion.identity;
    private readonly Transform[] _eyes = new Transform[2];
    private readonly Quaternion[] _eyeRest = new Quaternion[2];
    private readonly Quaternion[] _eyeLook = { Quaternion.identity, Quaternion.identity };
    private int _blinkAxis;
    private float _nextBlink = 2f, _blink;
    private Leg[] _legs;
    private int _waveLeg = -1, _offerLeg = -1;
    private float _waveT = -1f, _offerT = -1f;
    private Vector3 _offerSpot;
    private float _size;
    private readonly float[] _bend = new float[9];

    internal override Vector3 HeadPosition => _head ? _head.parent.TransformPoint(_headCenter) : transform.position;

    /// Billy's body from billy.glb, or null if there's no model (or it isn't Billy's rig).
    internal static BillyBody TryCreate(Transform npc)
    {
        GameObject template = BillyModel.Template;
        if (!template) return null;
        GameObject go = Instantiate(template, npc, false);
        go.name = "Body";
        var body = go.AddComponent<BillyBody>();
        try
        {
            if (body.Setup(npc)) return body;
        }
        catch (System.Exception e)
        {
            Plugin.Log.LogError("Setting up Billy's model failed: " + e);
        }
        DestroyImmediate(go);
        return null;
    }

    private bool Fail(string why)
    {
        Plugin.Log.LogWarning($"{BillyModel.FileName} isn't Billy's rig ({why}), so Billy has the built-in look.");
        return false;
    }

    private static Transform Bone(Transform skeleton, string prefix)
    {
        if (skeleton.name.StartsWith(prefix)) return skeleton;
        foreach (Transform child in skeleton)
        {
            Transform found = Bone(child, prefix);
            if (found) return found;
        }
        return null;
    }

    private bool Setup(Transform npc)
    {
        _root = npc;
        _size = Plugin.BillySize.Value;
        SkinnedMeshRenderer[] renderers = GetComponentsInChildren<SkinnedMeshRenderer>(true);
        if (renderers.Length == 0 || !renderers[0].rootBone) return Fail("no skinned meshes");
        Transform skeleton = renderers[0].rootBone;

        _head = Bone(skeleton, "Head_");
        _eyes[0] = Bone(skeleton, "EyeLeft_");
        _eyes[1] = Bone(skeleton, "EyeRight_");
        if (!_head || !_eyes[0] || !_eyes[1]) return Fail("no head or eye bones");

        // The meshes, by the part they belong to. The bind pose is the model's own space (see GlbLoader).
        SkinnedMeshRenderer headMesh = null;
        Bounds radioBounds = default;
        bool hasRadio = false;
        foreach (SkinnedMeshRenderer r in renderers)
        {
            string part = r.transform.parent ? r.transform.parent.name : "";
            if (part == "Head") headMesh = r;
            else if (part == "Coin" || part == "Tag") r.enabled = false; // props from the original scene
            else if (part == "RadioBase")
            {
                if (hasRadio) radioBounds.Encapsulate(r.sharedMesh.bounds);
                else radioBounds = r.sharedMesh.bounds;
                hasRadio = true;
            }
        }
        if (!headMesh) return Fail("no head mesh");

        // Size and place him: the head HeadWidth wide, its bottom HeadBottom above the floor, centred on his spot.
        Bounds head = headMesh.sharedMesh.bounds;
        float scale = HeadWidth * _size / head.size.x;
        transform.localRotation = Quaternion.identity;
        transform.localScale = Vector3.one * scale;
        transform.localPosition = new Vector3(-head.center.x * scale, HeadBottom * _size - head.min.y * scale, -head.center.z * scale + 0.04f * _size);

        // The tentacles and the radio hang off the head bone; move them to the skeleton's root so turning
        // the head doesn't swing them.
        var legs = new List<Leg>();
        for (int i = 1; i <= 6; i++)
        {
            Transform b = Bone(skeleton, $"TentacleBase{i}_");
            var segs = new Transform[9];
            bool ok = b;
            for (int k = 0; k < 9 && ok; k++) ok = segs[k] = Bone(skeleton, $"T{i}_P{k + 1}_");
            if (!ok) continue;
            b.SetParent(skeleton, true);
            legs.Add(new Leg { Base = b, Segs = segs });
        }
        if (legs.Count == 0) return Fail("no tentacle bones");
        Transform radio = Bone(skeleton, "RadioBase_");
        if (radio) radio.SetParent(skeleton, true);

        _headRest = _head.localRotation;
        _headRestPos = _head.localPosition;
        _headCenter = _head.parent.InverseTransformPoint(transform.TransformPoint(head.center));
        for (int e = 0; e < 2; e++) _eyeRest[e] = _eyes[e].localRotation;
        // Blinking squashes the eye along whichever of its axes points up.
        float best = -1f;
        Vector3[] axes = { _eyes[0].right, _eyes[0].up, _eyes[0].forward };
        for (int a = 0; a < 3; a++)
        {
            float d = Mathf.Abs(Vector3.Dot(axes[a], _root.up));
            if (d > best)
            {
                best = d;
                _blinkAxis = a;
            }
        }

        // Tentacles in a ring under the head, splayed outwards (less to the back, where the wall is).
        Vector3 centre = _root.InverseTransformPoint(transform.TransformPoint(head.center));
        float baseY = _root.InverseTransformPoint(transform.TransformPoint(new Vector3(head.center.x, head.min.y, head.center.z))).y + 0.06f * _size;
        float rx = head.size.x * 0.3f * scale, rz = head.size.z * 0.28f * scale;
        _legs = legs.ToArray();
        for (int i = 0; i < _legs.Length; i++)
        {
            Leg leg = _legs[i];
            float a = i * Mathf.PI * 2f / _legs.Length; // 0 = his side (+X), quarter turn = front
            leg.Base.position = _root.TransformPoint(new Vector3(centre.x + Mathf.Cos(a) * rx, baseY, centre.z + Mathf.Sin(a) * rz));
            leg.BaseLocalPos = leg.Base.localPosition;
            leg.BaseRest = leg.Base.localRotation;
            leg.SegRest = new Quaternion[leg.Segs.Length];
            for (int k = 0; k < leg.Segs.Length; k++) leg.SegRest[k] = leg.Segs[k].localRotation;
            Transform last = leg.Segs[leg.Segs.Length - 1], prev = leg.Segs[leg.Segs.Length - 2];
            leg.ChainLocal = leg.Base.InverseTransformDirection(last.position - leg.Base.position).normalized;
            leg.TipLocal = last.InverseTransformPoint(last.position + (last.position - prev.position));
            float sz = Mathf.Sin(a);
            leg.Out = new Vector3(Mathf.Cos(a), 0f, sz * (sz < 0f ? 0.3f : 0.6f)).normalized;
            leg.Axis = Vector3.Cross(Vector3.up, leg.Out).normalized;
            if (Vector3.Dot(Quaternion.AngleAxis(10f, leg.Axis) * Vector3.down, leg.Out) < 0f) leg.Axis = -leg.Axis;
            leg.Phase = i * 1.7f;
            leg.Tilt = SolveTilt(leg);
            // The front two do the gestures: the one on his +X side points at the counter, the other waves.
            if (sz > 0.5f && leg.Out.x > 0f) _offerLeg = i;
            if (sz > 0.5f && leg.Out.x < 0f) _waveLeg = i;
        }

        // The radio goes on the back right of the counter.
        if (radio && hasRadio)
        {
            Vector3 bottom = transform.TransformPoint(new Vector3(radioBounds.center.x, radioBounds.min.y, radioBounds.center.z));
            radio.position += _root.TransformPoint(new Vector3(0.37f, 0.945f, 0.8f)) - bottom;
        }

        Plugin.Log.LogInfo($"Billy's model is set up: {_legs.Length} tentacles (tilts {string.Join(", ", System.Array.ConvertAll(_legs, l => l.Tilt.ToString("0")))} deg), " +
                           $"head {head.size.x * scale:0.00} m wide at {HeadBottom * _size:0.00}-{HeadBottom * _size + head.size.y * scale:0.00} m, radio {(radio && hasRadio ? "on the counter" : "none")}.");
        return true;
    }

    // ---------- tentacles ----------

    /// Points a tentacle along dir (Billy's space) and bends each segment by _bend (degrees, outwards).
    private void PoseLeg(Leg leg, Vector3 dir)
    {
        leg.Base.localPosition = leg.BaseLocalPos;
        leg.Base.localRotation = leg.BaseRest;
        Vector3 chain = leg.Base.TransformDirection(leg.ChainLocal);
        leg.Base.rotation = Quaternion.FromToRotation(chain, _root.TransformDirection(dir)) * leg.Base.rotation;
        Vector3 axis = _root.TransformDirection(leg.Axis);
        for (int k = 0; k < leg.Segs.Length; k++)
        {
            Transform s = leg.Segs[k];
            s.localRotation = leg.SegRest[k];
            if (_bend[k] != 0f) s.rotation = Quaternion.AngleAxis(_bend[k], axis) * s.rotation;
        }
    }

    private static Vector3 Down(Leg leg, float tilt)
    {
        float r = tilt * Mathf.Deg2Rad;
        return Vector3.down * Mathf.Cos(r) + leg.Out * Mathf.Sin(r);
    }

    private float Lowest(Leg leg)
    {
        float y = float.MaxValue;
        foreach (Transform s in leg.Segs) y = Mathf.Min(y, _root.InverseTransformPoint(s.position).y);
        Transform last = leg.Segs[leg.Segs.Length - 1];
        return Mathf.Min(y, _root.InverseTransformPoint(last.TransformPoint(leg.TipLocal)).y);
    }

    /// How far out a tentacle leans so it just reaches the floor.
    private float SolveTilt(Leg leg)
    {
        System.Array.Copy(Curl, _bend, _bend.Length);
        float floor = 0.05f * _size; // about the tentacle's thickness
        float lo = 0f, hi = 70f;
        PoseLeg(leg, Down(leg, lo));
        if (Lowest(leg) > floor) return lo; // too short to reach: hangs straight
        PoseLeg(leg, Down(leg, hi));
        if (Lowest(leg) < floor) return hi;
        for (int i = 0; i < 16; i++)
        {
            float mid = (lo + hi) * 0.5f;
            PoseLeg(leg, Down(leg, mid));
            if (Lowest(leg) < floor) lo = mid;
            else hi = mid;
        }
        return (lo + hi) * 0.5f;
    }

    // ---------- gestures ----------

    internal override void Greet()
    {
        _waveT = 0f;
        _offerT = -1f;
    }

    internal override void Offer(Vector3 counterSpot)
    {
        if (_waveT >= 0f || _offerT >= 0f) return;
        _offerT = 0f;
        _offerSpot = counterSpot;
    }

    // ---------- glowing eyes in the dark ----------

    private Transform[] _eyeGlow, _eyeHalo;

    /// In his dark booth only his eyes show: two glows drawn on top of the darkness, following his eyes and blinks.
    internal void GlowEyes()
    {
        Material core = Art.Glow(new Color(0.85f, 0.93f, 1f) * 1.35f);
        Material halo = Art.Glow(new Color(0.35f, 0.55f, 1f) * 0.3f);
        _eyeGlow = new Transform[2];
        _eyeHalo = new Transform[2];
        for (int e = 0; e < 2; e++)
        {
            _eyeGlow[e] = MeshKit.Part(_root, "Eye Glow", MeshKit.Quad, core, Vector3.zero, Vector3.one * 0.01f, default, false).transform;
            _eyeHalo[e] = MeshKit.Part(_root, "Eye Halo", MeshKit.Quad, halo, Vector3.zero, Vector3.one * 0.01f, default, false).transform;
        }
    }

    private void UpdateEyeGlow(float t)
    {
        if (_eyeGlow == null) return;
        Camera cam = Camera.main;
        float open = _blink > 0f ? 0.12f : 1f;
        float s = 0.15f * _size * (0.96f + 0.04f * Mathf.Sin(t * 3.1f));
        for (int e = 0; e < 2; e++)
        {
            Vector3 p = _eyes[e].position;
            Vector3 toCam = cam ? (cam.transform.position - p).normalized : _root.forward;
            // A little towards the viewer, so the glow sits in front of the eye itself.
            p += toCam * (0.07f * _size);
            _eyeGlow[e].position = p;
            _eyeHalo[e].position = p;
            if (cam)
            {
                _eyeGlow[e].rotation = cam.transform.rotation;
                _eyeHalo[e].rotation = cam.transform.rotation;
            }
            _eyeGlow[e].localScale = new Vector3(s, s * open, 1f);
            _eyeHalo[e].localScale = new Vector3(s * 3f, s * 3f * Mathf.Lerp(0.5f, 1f, open), 1f);
        }
    }

    // ---------- every frame ----------

    internal override void Tick(float dt, float t, Vector3 look)
    {
        // Head: turns towards the look point around its middle, with a slow bob.
        Vector3 c = _head.parent.TransformPoint(_headCenter);
        Vector3 local = _root.InverseTransformPoint(look) - _root.InverseTransformPoint(c);
        float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -35f, 35f);
        float pitch = Mathf.Clamp(-Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -18f, 18f);
        _headLook = Quaternion.Slerp(_headLook, Quaternion.Euler(pitch, yaw, 4f * Mathf.Sin(t * 0.4f)), 1f - Mathf.Exp(-dt * 2.5f));
        Quaternion q = _root.rotation * _headLook * Quaternion.Inverse(_root.rotation);
        _head.localRotation = _headRest;
        _head.localPosition = _headRestPos;
        _head.rotation = q * _head.rotation;
        _head.position = c + q * (_head.position - c) + _root.up * (0.012f * _size * Mathf.Sin(t * 1.4f));

        // Eyes: follow the look point a little further than the head, and blink now and then.
        _nextBlink -= dt;
        if (_nextBlink <= 0f)
        {
            _blink = 0.15f;
            _nextBlink = Random.Range(2.5f, 6f);
        }
        _blink = Mathf.Max(0f, _blink - dt);
        Vector3 forward = q * _root.forward;
        for (int e = 0; e < 2; e++)
        {
            Transform eye = _eyes[e];
            eye.localRotation = _eyeRest[e];
            Quaternion want = Quaternion.RotateTowards(Quaternion.identity, Quaternion.FromToRotation(forward, look - eye.position), 22f);
            _eyeLook[e] = Quaternion.Slerp(_eyeLook[e], want, 1f - Mathf.Exp(-dt * 10f));
            eye.rotation = _eyeLook[e] * eye.rotation;
            Vector3 scale = Vector3.one;
            scale[_blinkAxis] = _blink > 0f ? 0.1f : 1f;
            eye.localScale = scale;
        }
        UpdateEyeGlow(t);

        // Gestures.
        float wave = 0f, offer = 0f;
        if (_waveT >= 0f)
        {
            _waveT += dt;
            wave = Bell(_waveT, WaveTime);
            if (_waveT > WaveTime) _waveT = -1f;
        }
        if (_offerT >= 0f)
        {
            _offerT += dt;
            offer = Bell(_offerT, OfferTime);
            if (_offerT > OfferTime) _offerT = -1f;
        }

        // Tentacles: a slow ripple; one waves, one reaches over the counter.
        for (int i = 0; i < _legs.Length; i++)
        {
            Leg leg = _legs[i];
            Vector3 dir = Down(leg, leg.Tilt);
            for (int k = 0; k < _bend.Length; k++)
                _bend[k] = Curl[k] + 0.9f * Mathf.Sin(t * 1.1f + leg.Phase + k * 0.55f);

            if (i == _waveLeg && wave > 0f)
            {
                Vector3 raised = (leg.Out * 0.5f + Vector3.up * 0.75f + Vector3.forward * 0.45f).normalized;
                dir = Vector3.Slerp(dir, raised, wave);
                for (int k = 0; k < _bend.Length; k++)
                    _bend[k] = Mathf.Lerp(_bend[k], -4f + 16f * Mathf.Sin(_waveT * 8f - k * 0.7f), wave);
            }
            else if (i == _offerLeg && offer > 0f)
            {
                Vector3 to = _root.InverseTransformDirection(_offerSpot + Vector3.up * 0.12f - leg.Base.position).normalized;
                dir = Vector3.Slerp(dir, to, offer);
                for (int k = 0; k < _bend.Length; k++)
                    _bend[k] = Mathf.Lerp(_bend[k], k < 6 ? -2f : 3f * Mathf.Sin(_offerT * 5f + k), offer);
            }
            PoseLeg(leg, dir);
        }
    }
}
