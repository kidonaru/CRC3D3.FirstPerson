using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CRC3D3.FirstPerson
{
    internal sealed class HeadHider
    {
        private readonly Dictionary<Renderer, ShadowCastingMode> _originalModes = new Dictionary<Renderer, ShadowCastingMode>();
        private readonly List<Renderer> _renderers = new List<Renderer>();
        private readonly List<Renderer> _destroyedRenderers = new List<Renderer>();
        private Maid _target;

        /// <summary>対象の頭を影だけにします。対象やレンダラーの変更に追従するため毎フレーム呼びます。</summary>
        public void Apply(Maid target)
        {
            if (_target != target)
                Restore();

            if (target == null || target.body0 == null || target.body0.trsHead == null)
            {
                Restore();
                return;
            }

            _target = target;
            _destroyedRenderers.Clear();
            foreach (var entry in _originalModes)
            {
                if (entry.Key == null)
                    _destroyedRenderers.Add(entry.Key);
            }

            foreach (var renderer in _destroyedRenderers)
                _originalModes.Remove(renderer);
            _destroyedRenderers.Clear();

            target.body0.trsHead.GetComponentsInChildren(true, _renderers);
            foreach (var renderer in _renderers)
            {
                if (renderer == null)
                    continue;

                if (!_originalModes.ContainsKey(renderer))
                    _originalModes.Add(renderer, renderer.shadowCastingMode);
                renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
        }

        /// <summary>変更した影設定を元へ戻します。破棄済みのものは飛ばし、何度呼んでも構いません。</summary>
        public void Restore()
        {
            foreach (var entry in _originalModes)
            {
                if (entry.Key != null)
                    entry.Key.shadowCastingMode = entry.Value;
            }

            _originalModes.Clear();
            _renderers.Clear();
            _destroyedRenderers.Clear();
            _target = null;
        }
    }
}
