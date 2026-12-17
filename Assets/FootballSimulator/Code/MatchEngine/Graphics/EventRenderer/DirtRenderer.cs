
using UnityEngine;

namespace FStudio.MatchEngine.Graphics.EventRenderer {
    public class DirtRenderer : AbstractEventRenderer<DirtRenderer> {
        [SerializeField] private Transform[] m_prefabs;

        protected override Transform[] prefabs() => m_prefabs;

        [SerializeField] private new Camera camera;

        protected override void Start() {
            base.Start();

            // The dirt camera is disabled and only renders when a kick leaves a mark, but the
            // pitch shader samples its texture from the first frame. A render texture that was
            // never drawn has undefined content on Metal (iOS), which painted the whole pitch
            // black until the first mark. Start every match from a clean texture.
            ClearTexture();
            camera.Render();
        }

        private void ClearTexture() {
            var target = camera.targetTexture;
            if (target == null) {
                return;
            }

            var previous = RenderTexture.active;
            RenderTexture.active = target;
            GL.Clear(true, true, camera.backgroundColor);
            RenderTexture.active = previous;
        }

        public void SetPosition (int prefabId, Vector3 position, Quaternion rotation = default) {
            var pref = pool[prefabId].Get();
            pref.position = position;
            pref.rotation = rotation;
            pref.gameObject.SetActive(true);

            camera.Render();
        }
    }
}