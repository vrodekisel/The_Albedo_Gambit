using UnityEngine;

namespace AlbedoGambit.Prototype
{
    [RequireComponent(typeof(Camera)), DisallowMultipleComponent]
    public sealed class BattleCameraZoom : MonoBehaviour
    {
        [SerializeField] private PartyChainController party;
        [SerializeField, Min(1f)] private float magnification = 1.2f;
        [SerializeField, Min(0.01f)] private float duration = 0.3f;
        private Camera view;
        private float initialSize;
        private float progress;

        private void OnEnable()
        {
            view = GetComponent<Camera>();
            initialSize = view.orthographicSize;
            progress = 0f;
        }

        private void LateUpdate()
        {
            float target = party && party.Mode == PartyMode.Chess ? 1f : 0f;
            if (progress == target) return;
            progress = Mathf.MoveTowards(progress, target, Time.deltaTime / duration);
            view.orthographicSize = Mathf.SmoothStep(initialSize, initialSize / magnification, progress);
        }

        private void OnDisable()
        {
            if (view) view.orthographicSize = initialSize;
        }
    }
}
