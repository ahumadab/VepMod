using System;
using System.Collections.Generic;
using UnityEngine;
using VepMod.Enemies.Whispral.Visuals;
using VepMod.VepFramework;

namespace VepMod.Enemies.Whispral;

/// <summary>
///     Hallucinations staring into a lens, head turned as far as it takes, until <see cref="Dispose" /> gives them back
///     the pose they had. Both belong to one frame, once its animations have run: nothing else writes the pupils back.
/// </summary>
internal sealed class LensStare : IDisposable
{
    private static readonly VepLogger LOG = VepLogger.Create<LensStare>();

    private readonly Pose _lens;
    private readonly List<Face> _faces = new();

    public LensStare(Pose lens)
    {
        _lens = lens;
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
            var face = new Face(hallucination, _lens);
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

        private readonly Transform _body;
        private readonly Transform _headBottom;
        private readonly Transform _headTop;
        private readonly Eye _left;
        private readonly Pose _lens;
        private readonly string _name;
        private readonly Eye _right;

        private readonly List<(Transform Bone, Quaternion Rotation, Vector3 Scale)> _recorded = new();
        private readonly string _before = "";

        public Face(Hallucination hallucination, Pose lens)
        {
            _name = hallucination.name;
            _lens = lens;
            _body = Find(hallucination.transform, "code_body_top_side");
            // The head mesh's lower half, which carries the upper one and the head cosmetics.
            _headBottom = Find(_body, "code_head_bot_side");
            _headTop = Find(_headBottom, "code_head_top");
            _left = new Eye(Find(_headTop, "code_eye_left"), "ANIM PUPIL LEFT");
            _right = new Eye(Find(_headTop, "code_eye_right"), "ANIM PUPIL RIGHT");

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
        }

        public void GiveBack()
        {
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
                      $"{Vector3.Angle(_lens.forward, toEyes):F0}° off the lens's axis: {Measure()}");
        }

        public void LogGivenBack()
        {
            LOG.Debug($"{_name} given back its pose: {Measure()}; before the stare: {_before}");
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
