using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VepMod.Enemies.Whispral.Visuals;
using VepMod.VepFramework;

namespace VepMod.Enemies.Whispral;

/// <summary>
///     Hallucinations staring into a lens, head turned as far as it takes and body in the altered look, until
///     <see cref="Dispose" /> gives them back the pose they had. Both belong to one frame, once its animations have run:
///     nothing else writes the pupils back.
/// </summary>
internal sealed class LensStare : IDisposable
{
    // How far the darkening of the presence reaches past a Hallucination, in heights of the Photo, and the size of its
    // dirt.
    private const float DarkeningReach = 0.6f;
    private const float DirtScale = 0.02f; // per px

    private static readonly VepLogger LOG = VepLogger.Create<LensStare>();
    private static readonly int DarkenAroundId = Shader.PropertyToID("_DarkenAround");

#if DEBUG
    private static int _alteredLook;
#endif

    private readonly Pose _lens;
    private readonly Material? _look = AlteredLook;
    private readonly List<Face> _faces = new();

    public LensStare(Pose lens)
    {
        _lens = lens;
    }

    /// <summary>The first candidate, unless the dev key switched to another; null in a bundle without them.</summary>
    private static Material? AlteredLook
    {
        get
        {
            var looks = HallucinationPrefabLoader.AlteredLooks;
            if (looks.Length == 0) return null;
#if DEBUG
            return looks[_alteredLook % looks.Length];
#else
            return looks[0];
#endif
        }
    }

    public static string AlteredLookName => AlteredLook ? AlteredLook!.name : "none, the usual body";

#if DEBUG
    /// <summary>The next candidate, back to the first after the last.</summary>
    public static string SwitchAlteredLook()
    {
        var count = HallucinationPrefabLoader.AlteredLooks.Length;
        _alteredLook = count == 0 ? 0 : (_alteredLook + 1) % count;
        return $"{AlteredLookName} ({_alteredLook + 1}/{count})";
    }
#endif

    /// <summary>
    ///     Darkens and dirties the Photo around the Hallucinations when the altered look asks for it (the presence), and
    ///     leaves them clear. Their own materials cannot reach past their outline. Before the Photo Camera's own look, or
    ///     the manor's Photos get colours back.
    /// </summary>
    /// <param name="toPixel">A point of the level to its pixel on the Photo, and its depth in front of the lens.</param>
    public void DarkenAround(Texture2D pixels, Func<Vector3, Vector3> toPixel)
    {
        var strength = _look && _look!.HasProperty(DarkenAroundId) ? _look.GetFloat(DarkenAroundId) : 0f;
        if (strength <= 0f) return;

        var areas = _faces.Select(face => face.AreaOnPhoto(toPixel)).OfType<Rect>().ToList();
        if (areas.Count == 0) return;

        var colours = pixels.GetPixels32();
        var dirtOffset = UnityEngine.Random.value * 100f;
        for (var y = 0; y < pixels.height; y++)
        {
            for (var x = 0; x < pixels.width; x++)
            {
                var away = float.MaxValue;
                foreach (var area in areas) away = Mathf.Min(away, DistanceTo(area, x, y));
                var darkness = Mathf.SmoothStep(0f, 1f, away / (DarkeningReach * pixels.height));
                var dirt = Mathf.PerlinNoise(x * DirtScale + dirtOffset, y * DirtScale);
                var kept = Mathf.Clamp01(1f - strength * darkness * (0.6f + 0.8f * dirt));
                var i = y * pixels.width + x;
                colours[i] = Color32.Lerp(new Color32(0, 0, 0, 255), colours[i], kept);
            }
        }

        pixels.SetPixels32(colours);
        pixels.Apply();
        if (LOG.DebugEnabled)
        {
            LOG.Debug($"Photo darkened around {areas.Count} Hallucinations by {AlteredLookName}, strength " +
                      $"{strength:F2}: {string.Join(", ", areas.Select(area => $"{area.width:F0} x {area.height:F0} px at {area.center:F0}"))}");
        }
    }

    private static float DistanceTo(Rect area, int x, int y)
    {
        var dx = Mathf.Max(area.xMin - x, 0f, x - area.xMax);
        var dy = Mathf.Max(area.yMin - y, 0f, y - area.yMax);
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    public void Dispose()
    {
        try
        {
            if (LOG.DebugEnabled) _faces.ForEach(face => face.LogStare());
        }
        finally
        {
            _faces.ForEach(face => face.GiveBack());
        }

        if (LOG.DebugEnabled) _faces.ForEach(face => face.LogGivenBack());
    }

    public void Add(Hallucination hallucination)
    {
        try
        {
            var face = new Face(hallucination, _lens, _look);
            // Before it turns: a stare that fails halfway is given back too.
            _faces.Add(face);
            face.Stare();
        }
        catch (Exception ex)
        {
            LOG.Warning($"{hallucination.name} does not stare into the lens: {ex}");
        }
    }

    private sealed class Face
    {
        // Turning the head moves the eyes it is aimed from, so the aim closes in: under 1° left from a lens 0.5 m away.
        private const int HeadAimPasses = 8;

        private readonly AlteredBody _alteredBody;
        private readonly Transform _body;
        private readonly Transform _headBottom;
        private readonly Transform _headTop;
        private readonly Eye _left;
        private readonly Pose _lens;
        private readonly string _name;
        private readonly Eye _right;

        private readonly List<(Transform Bone, Quaternion Rotation, Vector3 Scale)> _recorded = new();
        private readonly string _before = "";

        public Face(Hallucination hallucination, Pose lens, Material? look)
        {
            _name = hallucination.name;
            _lens = lens;
            _body = Find(hallucination.transform, "code_body_top_side");
            // The head mesh's lower half, which carries the upper one and the head cosmetics.
            _headBottom = Find(_body, "code_head_bot_side");
            _headTop = Find(_headBottom, "code_head_top");
            _left = new Eye(Find(_headTop, "code_eye_left"), "ANIM PUPIL LEFT");
            _right = new Eye(Find(_headTop, "code_eye_right"), "ANIM PUPIL RIGHT");

            _alteredBody = new AlteredBody(hallucination.transform, look, _left, _right);

            Record(_headBottom);
            foreach (var bone in _left.Bones) Record(bone);
            foreach (var bone in _right.Bones) Record(bone);
            if (LOG.DebugEnabled) _before = Measure();
        }

        private Vector3 BetweenEyes => (_left.Position + _right.Position) / 2f;

        public void Stare()
        {
            for (var pass = 0; pass < HeadAimPasses; pass++)
            {
                var facingLens = Quaternion.LookRotation(_lens.position - BetweenEyes);
                // The upper half faces the lens: a spring, and the mouth when it speaks, turn it on the lower one.
                _headBottom.rotation = facingLens * Quaternion.Inverse(_headTop.rotation) * _headBottom.rotation;
            }

            _left.Stare(_lens.position, _headTop.up);
            _right.Stare(_lens.position, _headTop.up);
            _alteredBody.Alter();
        }

        public Rect? AreaOnPhoto(Func<Vector3, Vector3> toPixel)
        {
            return _alteredBody.AreaOnPhoto(toPixel);
        }

        public void GiveBack()
        {
            _alteredBody.GiveBack();
            foreach (var (bone, rotation, scale) in _recorded)
            {
                if (!bone) continue;

                bone.localRotation = rotation;
                bone.localScale = scale;
            }
        }

        // Measured as the stare ends, the render done: what the lens saw.
        public void LogStare()
        {
            var toEyes = BetweenEyes - _lens.position;
            LOG.Debug($"{_name} stares into the lens, {toEyes.magnitude:F1} m away and " +
                      $"{Vector3.Angle(_lens.forward, toEyes):F0}° off the lens's axis: {Measure()}; " +
                      _alteredBody.Altered);
        }

        public void LogGivenBack()
        {
            LOG.Debug($"{_name} given back its pose: {Measure()}; before the stare: {_before}; " +
                      _alteredBody.GivenBack);
        }

        private string Measure()
        {
            var toLens = _lens.position - BetweenEyes;
            var bodyAngle = Vector3.Angle(Vector3.ProjectOnPlane(_body.forward, Vector3.up),
                Vector3.ProjectOnPlane(toLens, Vector3.up));
            var headAngle = Vector3.Angle(_headTop.forward, toLens);
            InvariantLogMessage measures =
                $"body {bodyAngle:F0}° from the lens, head {headAngle:F1}°, left eye {_left.Measure(_lens.position)}, " +
                $"right eye {_right.Measure(_lens.position)}";
            return measures.ToString();
        }

        private void Record(Transform bone)
        {
            _recorded.Add((bone, bone.localRotation, bone.localScale));
        }
    }

    // The body's materials swapped for the render alone: every mesh of the cloned rig but the eyes, and the map tool,
    // whose screen is text.
    private sealed class AlteredBody
    {
        // The player's own texture and colour, which a candidate may keep (the presence's dead colours).
        private static readonly int AlbedoTexture = Shader.PropertyToID("_AlbedoTexture");
        private static readonly int AlbedoColor = Shader.PropertyToID("_AlbedoColor");
        private static readonly int[] AlbedoPlacement =
        {
            Shader.PropertyToID("_TilingX"), Shader.PropertyToID("_TilingY"),
            Shader.PropertyToID("_OffsetX"), Shader.PropertyToID("_OffsetY")
        };

        private readonly Material? _look;
        private readonly List<(Renderer Renderer, Material[] Materials, MaterialPropertyBlock? Block)> _recorded = new();
        private int _swapped;

        public AlteredBody(Transform hallucination, Material? look, Eye left, Eye right)
        {
            _look = look;
            if (!look) return;

            var rig = Find(hallucination, "[RIG]");
            var mapTool = HallucinationVisualsClone.FindChildByName(rig, "Map Tool");
            // Particles would turn into solid quads.
            var body = rig.GetComponentsInChildren<Renderer>(true).Where(renderer =>
                renderer is MeshRenderer or SkinnedMeshRenderer && !left.Holds(renderer.transform) &&
                !right.Holds(renderer.transform) && !(mapTool && renderer.transform.IsChildOf(mapTool)));
            foreach (var renderer in body)
            {
                MaterialPropertyBlock? block = null;
                if (renderer.HasPropertyBlock())
                {
                    block = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(block);
                }

                _recorded.Add((renderer, renderer.sharedMaterials, block));
            }
        }

        public string Altered => _look
            ? $"altered look {_look!.name} on {_swapped} materials of {_recorded.Count} renderers, eyes left alone"
            : "no altered look";

        // Counted again on the renderers: the materials they hold now against those recorded.
        public string GivenBack
        {
            get
            {
                var givenBack = _recorded.Where(recorded => recorded.Renderer).Sum(recorded =>
                    recorded.Renderer.sharedMaterials.Where((material, i) =>
                        i < recorded.Materials.Length && material == recorded.Materials[i]).Count());
                return $"{givenBack} materials put back of {_swapped} swapped";
            }
        }

        public void Alter()
        {
            foreach (var (renderer, materials, _) in _recorded)
            {
                var block = new MaterialPropertyBlock();
                var own = materials.FirstOrDefault(material => material);
                if (own && own!.HasProperty(AlbedoTexture) && own.GetTexture(AlbedoTexture))
                {
                    block.SetTexture(AlbedoTexture, own.GetTexture(AlbedoTexture));
                }

                if (own && own!.HasProperty(AlbedoColor)) block.SetColor(AlbedoColor, own.GetColor(AlbedoColor));
                foreach (var id in AlbedoPlacement)
                {
                    if (own && own!.HasProperty(id)) block.SetFloat(id, own.GetFloat(id));
                }

                renderer.sharedMaterials = Enumerable.Repeat(_look!, materials.Length).ToArray();
                renderer.SetPropertyBlock(block);
                _swapped += materials.Length;
            }
        }

        // Where the altered body stands on the Photo; null when part of it is behind the lens.
        public Rect? AreaOnPhoto(Func<Vector3, Vector3> toPixel)
        {
            var shown = _recorded.Select(recorded => recorded.Renderer)
                .Where(renderer => renderer && renderer.enabled && renderer.gameObject.activeInHierarchy).ToList();
            if (shown.Count == 0) return null;

            var bounds = shown[0].bounds;
            foreach (var renderer in shown) bounds.Encapsulate(renderer.bounds);
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            for (var corner = 0; corner < 8; corner++)
            {
                var pixel = toPixel(bounds.center + Vector3.Scale(bounds.extents,
                    new Vector3((corner & 1) * 2 - 1, (corner & 2) - 1, (corner & 4) / 2 - 1)));
                if (pixel.z <= 0f) return null;
                min = Vector2.Min(min, pixel);
                max = Vector2.Max(max, pixel);
            }

            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        public void GiveBack()
        {
            foreach (var (renderer, materials, block) in _recorded)
            {
                if (!renderer) continue;

                renderer.sharedMaterials = materials;
                renderer.SetPropertyBlock(block);
            }
        }
    }

    private sealed class Eye
    {
        // The game's `crazy` expression: lids at rest, which is fully open, and these pupils.
        private const float StarePupilSize = 0.35f;

        private readonly Transform _eye;
        private readonly Transform _lowerLid;
        private readonly Transform _lowerLidTilt;
        private readonly Transform _pupil;
        private readonly Transform _pupilScale;
        private readonly Transform _upperLid;
        private readonly Transform _upperLidTilt;

        public Eye(Transform eye, string pupil)
        {
            _eye = eye;
            _upperLid = Find(eye, "eyelid_upper");
            _upperLidTilt = Find(eye, "eyelid_upper_rotation");
            _lowerLid = Find(eye, "eyelid_lower");
            _lowerLidTilt = Find(eye, "eyelid_lower_rotation");
            _pupil = Find(eye, pupil);
            _pupilScale = Find(eye, $"{pupil} SCALE");
        }

        public Vector3 Position => _eye.position;

        /// <summary>The eyeball, the pupil and the lids.</summary>
        public bool Holds(Transform part)
        {
            return part.IsChildOf(_eye);
        }

        public IEnumerable<Transform> Bones =>
            new[] { _eye, _upperLid, _upperLidTilt, _lowerLid, _lowerLidTilt, _pupil, _pupilScale };

        public void Stare(Vector3 lens, Vector3 up)
        {
            _eye.rotation = Quaternion.LookRotation(lens - _eye.position, up);
            _upperLid.localRotation = Quaternion.identity;
            _upperLidTilt.localRotation = Quaternion.identity;
            _lowerLid.localRotation = Quaternion.identity;
            _lowerLidTilt.localRotation = Quaternion.identity;
            // The copied visuals keep the pupils the Imitated Player had as they were copied.
            _pupil.localScale = Vector3.one * StarePupilSize;
            _pupilScale.localScale = Vector3.one;
        }

        public string Measure(Vector3 lens)
        {
            var offLens = Vector3.Angle(_eye.forward, lens - _eye.position);
            var pupilSize = _pupil.localScale.x * _pupilScale.localScale.x;
            // Some cosmetics shrink an eye to nothing.
            InvariantLogMessage measures =
                $"{offLens:F1}° (size {_eye.localScale.x:F2}, pupil {pupilSize:F2}, upper lid " +
                $"{FromOpen(_upperLidTilt, _upperLid):F0}° and lower lid {FromOpen(_lowerLidTilt, _lowerLid):F0}° from open)";
            return measures.ToString();
        }

        private static float FromOpen(Transform tilt, Transform lid)
        {
            return Quaternion.Angle(Quaternion.identity, tilt.localRotation * lid.localRotation);
        }
    }

    private static Transform Find(Transform root, string name)
    {
        var bone = HallucinationVisualsClone.FindChildByName(root, name);
        if (bone == null) throw new InvalidOperationException($"no {name} under {root.name}");
        return bone;
    }
}
