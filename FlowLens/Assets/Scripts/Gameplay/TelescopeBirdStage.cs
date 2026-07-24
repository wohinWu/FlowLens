using UnityEngine;

namespace FlowLens.Gameplay
{
    /// <summary>
    /// 望远镜「鸟」中间层。放在静态背景层与动态前景层之间，
    /// 按观察状态驱动鸟的可见度 / 走动 / 动画，实现「在前景植物中穿梭出现」。
    ///
    /// 三态：
    ///   Quiet   无鸟（安静）——隐藏。
    ///   Shadow  鸟影（有线索）——半透明、缓慢穿梭。
    ///   Sighted 鸟停留（已发现）——清晰、走动/停留。
    ///
    /// 设计为「渐进增强」：即使没有 Animator/序列帧，靠透明度渐变 + 脚本走动也能有动感；
    /// 后期接上 Animator（序列帧走动）会更精细，无需改调用方。
    /// </summary>
    public class TelescopeBirdStage : MonoBehaviour
    {
        public enum BirdState { Quiet, Shadow, Sighted }

        [Header("鸟视觉")]
        [Tooltip("鸟的视觉根节点（应位于背景层之后、前景层之前）。")]
        [SerializeField] private GameObject _birdRoot;
        [Tooltip("控制鸟整体透明度（鸟影态半透明）。挂在 _birdRoot 上。")]
        [SerializeField] private CanvasGroup _canvasGroup;
        [Tooltip("走动位移作用对象，默认取 _birdRoot 的 RectTransform。")]
        [SerializeField] private RectTransform _wanderRoot;

        [Header("Animator（可选，后期换序列帧走动动画）")]
        [SerializeField] private Animator _animator;
        [Tooltip("Animator 里的 int 参数名：0=Quiet 1=Shadow 2=Sighted。留空则不驱动 Animator。")]
        [SerializeField] private string _stateIntParam = "State";

        [Header("透明度")]
        [SerializeField, Range(0f, 1f)] private float _shadowAlpha = 0.4f;
        [SerializeField, Range(0f, 1f)] private float _sightedAlpha = 1f;
        [Tooltip("透明度渐变速度（每秒）。")]
        [SerializeField] private float _fadeSpeed = 4f;

        [Header("走动（脚本位移：无序列帧也能穿梭出现）")]
        [Tooltip("启用后鸟会左右缓慢移动，配合前景遮挡形成穿梭感。")]
        [SerializeField] private bool _wander = true;
        [Tooltip("左右移动的最大水平幅度（像素）。")]
        [SerializeField] private float _wanderRangeX = 120f;
        [SerializeField] private float _wanderSpeed = 0.5f;
        [Tooltip("鸟影态相对走动速度倍率（更慢更神秘）。")]
        [SerializeField] private float _shadowSpeedScale = 0.6f;
        [Tooltip("按移动方向翻转朝向（通过 localScale.x 正负）。")]
        [SerializeField] private bool _faceByDirection = true;

        private BirdState _state = BirdState.Quiet;
        private float _targetAlpha;
        private float _phase;
        private Vector2 _basePos;
        private Vector3 _baseScale = Vector3.one;

        private void Awake()
        {
            if (_wanderRoot == null && _birdRoot != null) _wanderRoot = _birdRoot.transform as RectTransform;
            if (_wanderRoot != null) { _basePos = _wanderRoot.anchoredPosition; _baseScale = _wanderRoot.localScale; }
            _phase = Random.value * Mathf.PI * 2f;

            // 立即应用初始（安静）态。
            SetState(BirdState.Quiet);
            if (_canvasGroup != null) _canvasGroup.alpha = _targetAlpha;
            if (_birdRoot != null) _birdRoot.SetActive(false);
        }

        /// <summary>切换观察状态；透明度会平滑过渡，Animator/走动同步更新。</summary>
        public void SetState(BirdState state)
        {
            _state = state;
            _targetAlpha = state switch
            {
                BirdState.Sighted => _sightedAlpha,
                BirdState.Shadow => _shadowAlpha,
                _ => 0f,
            };

            if (_birdRoot != null && state != BirdState.Quiet && !_birdRoot.activeSelf)
                _birdRoot.SetActive(true);

            if (_animator != null && !string.IsNullOrEmpty(_stateIntParam))
                _animator.SetInteger(_stateIntParam, (int)state);
        }

        private void Update()
        {
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = Mathf.MoveTowards(_canvasGroup.alpha, _targetAlpha, _fadeSpeed * Time.deltaTime);
                if (_birdRoot != null)
                {
                    bool visible = _state != BirdState.Quiet || _canvasGroup.alpha > 0.001f;
                    if (_birdRoot.activeSelf != visible) _birdRoot.SetActive(visible);
                }
            }

            if (_wander && _wanderRoot != null && _state != BirdState.Quiet)
            {
                float speed = _wanderSpeed * (_state == BirdState.Shadow ? _shadowSpeedScale : 1f);
                _phase += speed * Time.deltaTime;
                _wanderRoot.anchoredPosition = _basePos + new Vector2(Mathf.Sin(_phase) * _wanderRangeX, 0f);
                if (_faceByDirection)
                {
                    float sx = Mathf.Abs(_baseScale.x) * (Mathf.Cos(_phase) >= 0f ? 1f : -1f);
                    _wanderRoot.localScale = new Vector3(sx, _baseScale.y, _baseScale.z);
                }
            }
        }
    }
}
