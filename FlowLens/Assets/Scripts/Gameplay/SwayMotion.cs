using UnityEngine;

namespace FlowLens.Gameplay
{
    /// <summary>
    /// 让前景植物/芦苇产生正弦摇摆（纯脚本，零美术、零关键帧）。
    /// 挂到前景每一株植物上；多株可各自随机相位，形成错落的风吹效果。
    /// 建议把该植物 RectTransform 的 Pivot 设到底部中点，摇摆才会「从根部摆」。
    /// </summary>
    public class SwayMotion : MonoBehaviour
    {
        [Header("摇摆")]
        [Tooltip("左右摆动的最大角度（度）。")]
        [SerializeField] private float _swayAngleDeg = 6f;
        [Tooltip("摆动速度（越大越快）。")]
        [SerializeField] private float _swaySpeed = 1.2f;
        [Tooltip("附加的位置摆动幅度（像素，可留 0）。")]
        [SerializeField] private Vector2 _swayOffset = new Vector2(3f, 0f);

        [Header("相位")]
        [Tooltip("开局随机相位，让多株植物不同步。")]
        [SerializeField] private bool _randomizePhase = true;
        [SerializeField] private float _phase;

        private RectTransform _rt;
        private Vector2 _basePos;
        private Quaternion _baseRot;

        private void Awake()
        {
            _rt = transform as RectTransform;
            _baseRot = transform.localRotation;
            if (_rt != null) _basePos = _rt.anchoredPosition;
            if (_randomizePhase) _phase = Random.value * Mathf.PI * 2f;
        }

        private void Update()
        {
            float s = Mathf.Sin(Time.time * _swaySpeed + _phase);
            transform.localRotation = _baseRot * Quaternion.Euler(0f, 0f, s * _swayAngleDeg);
            if (_rt != null) _rt.anchoredPosition = _basePos + _swayOffset * s;
        }
    }
}
