using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game;
using Newtonsoft.Json.Linq;
using Unity.Cinemachine;
using UnityEngine;

namespace ValennaBattle
{
    internal sealed class SkillCamera : IDisposable
    {
        private readonly struct Beat
        {
            internal readonly float Start, Peak, Hold, End, Zoom, Focus;

            internal Beat(JToken cue)
            {
                Start = (float)cue[0];
                Peak = (float)cue[1];
                Hold = (float)cue[2];
                End = (float)cue[3];
                Zoom = (float)cue[4];
                Focus = (float)cue[5];
            }

            internal float ScaleAt(float time) => time < Peak
                ? Mathf.SmoothStep(1f, Zoom, Mathf.InverseLerp(Start, Peak, time))
                : Mathf.SmoothStep(Zoom, 1f, Mathf.InverseLerp(Hold, End, time));
        }

        private static readonly Lazy<Dictionary<int, Beat[]>> Tracks = new Lazy<Dictionary<int, Beat[]>>(Load);
        private static SkillCamera _active;
        private readonly Camera _camera;
        private readonly BattleFightContent _fight;
        private readonly Beat[] _beats;
        private Vector3 _source, _target;
        private float _time, _maxZoom;
        private bool _applied;
        private Vector3 _basePosition, _shotPosition;
        private float _baseSize, _shotSize;

        private SkillCamera(Camera camera, Beat[] beats)
        {
            _camera = camera;
            _fight = BattleHelper.FightContent;
            _beats = beats;
            CinemachineCore.CameraUpdatedEvent.AddListener(Apply);
        }

        private static Dictionary<int, Beat[]> Load()
        {
            try
            {
                using var stream = typeof(SkillCamera).Assembly.GetManifestResourceStream("ValennaBattle.SkillCamera.json");
                using var reader = new StreamReader(stream);
                var config = JObject.Parse(reader.ReadToEnd());
                if ((bool?)config["enabled"] != true) return new Dictionary<int, Beat[]>();
                return ((JObject)config["tracks"]).Properties().ToDictionary(
                    entry => int.Parse(entry.Name), entry => entry.Value.Select(cue => new Beat(cue)).ToArray());
            }
            catch (Exception error)
            {
                ValennaPlugin.Instance.Report(error);
                return new Dictionary<int, Beat[]>();
            }
        }

        internal static SkillCamera Begin(Camera camera, int skill)
        {
            if (_active != null || camera == null || !camera.orthographic || !camera.TryGetComponent<CinemachineBrain>(out _) ||
                !Tracks.Value.TryGetValue(skill, out var beats) || beats.Length == 0) return null;
            return _active = new SkillCamera(camera, beats);
        }

        internal void Advance(float time, Vector3 source, Vector3 target, float maxZoom = 1.8f)
        {
            _time = time;
            _source = source;
            _target = target;
            _maxZoom = maxZoom;
        }

        private void Apply(CinemachineBrain brain)
        {
            if (_camera == null || !StrikeSequence.CanContinueBattle(_fight))
            {
                Dispose();
                return;
            }
            if (brain.OutputCamera != _camera) return;
            Restore();
            if (!_camera.orthographic || BattleHelper.GameOptionIsBreak) return;

            foreach (Beat beat in _beats)
            {
                if (_time <= beat.Start) break;
                if (_time >= beat.End) continue;
                float zoom = Mathf.Min(beat.ScaleAt(_time), _maxZoom);
                var view = _camera.transform;
                _basePosition = view.position;
                _baseSize = _camera.orthographicSize;
                Vector3 toFocus = Vector3.Lerp(_source, _target, beat.Focus) - _basePosition;
                float pan = Mathf.InverseLerp(1f, 1.26f, zoom) * 0.84f;
                _shotPosition = _basePosition + Vector3.ProjectOnPlane(toFocus, view.forward) * pan;
                _shotSize = _baseSize / zoom;
                view.position = _shotPosition;
                _camera.orthographicSize = _shotSize;
                _applied = true;
                break;
            }
        }

        private void Restore()
        {
            if (!_applied) return;
            _applied = false;
            if (_camera == null) return;
            // 原生镜头可能已切走，只复原仍由这一拍写入的数值。
            if (_camera.transform.position.Equals(_shotPosition)) _camera.transform.position = _basePosition;
            if (_camera.orthographicSize.Equals(_shotSize)) _camera.orthographicSize = _baseSize;
        }

        public void Dispose()
        {
            if (!ReferenceEquals(_active, this)) return;
            _active = null;
            CinemachineCore.CameraUpdatedEvent.RemoveListener(Apply);
            Restore();
        }
    }
}
