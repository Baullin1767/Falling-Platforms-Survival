using UnityEngine;

namespace FallingPlatformsSurvival
{
    [RequireComponent(typeof(BoxCollider2D))]
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class PlatformBehaviour : MonoBehaviour
    {
        [Header("Collapse")]
        [SerializeField] private float fallGravityScale = 2.25f;
        [SerializeField] private float vanishRecycleDelay = 0.12f;
        [SerializeField] private float fallAngularVelocity = 75f;

        private PlatformManager manager;
        private BoxCollider2D boxCollider;
        private Rigidbody2D body;
        private bool initialized;
        private bool scoredThisActivation;
        public bool TryScoreLanding()
        {
            if (scoredThisActivation || !gameObject.activeInHierarchy) return false;
            scoredThisActivation = true;
            return true;
        }
        private IPlatformLandingResponder[] landingResponders;

        private float collapseDelay;
        private float countdownRemaining;
        private float recycleTimer;
        private Vector2 movementDelta;
        private bool simulationEnabled = true;
        private Vector2 frozenVelocity;
        private float frozenAngularVelocity;
        public bool SimulationEnabled => simulationEnabled;
        // Rigidbody2D.simulated=false removes fixtures from queries; use authored geometry.
        public Bounds WorldBounds
        {
            get
            {
                EnsureInitialized();
                var center = transform.TransformPoint(boxCollider.offset);
                var right = transform.TransformVector(new Vector3(boxCollider.size.x, 0, 0));
                var up = transform.TransformVector(new Vector3(0, boxCollider.size.y, 0));
                return new Bounds(center, new Vector3(Mathf.Abs(right.x) + Mathf.Abs(up.x),
                    Mathf.Abs(right.y) + Mathf.Abs(up.y), .1f));
            }
        }
        public bool IsSafeReviveSupport => CollapseState == PlatformCollapseState.Idle
            && GetComponent<MovingPlatform>() == null && GetComponent<FragilePlatform>() == null
            && GetComponent<SpringPlatform>() == null;

        public int PlatformId { get; private set; }
        public PlatformCollapseMode CollapseMode { get; private set; }
        public PlatformCollapseState CollapseState { get; private set; } = PlatformCollapseState.Recycling;
        public float CountdownRemaining => countdownRemaining;
        public Vector2 MovementDelta => movementDelta;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void Update()
        {
            EnsureInitialized();

            if (!gameObject.activeSelf || !simulationEnabled || FallingPlatformsSurvival.Platform.PlatformServices.Lifecycle.IsPaused)
            {
                return;
            }

            if (CollapseState == PlatformCollapseState.Triggered && manager != null && manager.SimulationActive)
            {
                countdownRemaining = Mathf.Max(0f, countdownRemaining - Time.deltaTime);

                if (countdownRemaining <= 0f)
                {
                    Collapse();
                }
            }

            if (CollapseState == PlatformCollapseState.Vanished)
            {
                recycleTimer -= Time.deltaTime;
                if (recycleTimer <= 0f && manager != null)
                {
                    manager.RecyclePlatform(this);
                }
            }
        }

        public void Initialize(PlatformManager owner, int id)
        {
            EnsureInitialized();
            manager = owner;
            PlatformId = id;
        }

        public void Activate(Vector2 position, Vector2 scale, float timerSeconds, float fallWeight)
        {
            EnsureInitialized();

            collapseDelay = timerSeconds;
            scoredThisActivation = false;
            countdownRemaining = timerSeconds;
            CollapseMode = Random.value <= fallWeight ? PlatformCollapseMode.Fall : PlatformCollapseMode.Vanish;
            CollapseState = PlatformCollapseState.Idle;
            recycleTimer = 0f;
            movementDelta = Vector2.zero;

            transform.position = position;
            transform.rotation = Quaternion.identity;
            transform.localScale = new Vector3(scale.x, scale.y, 1f);

            boxCollider.enabled = true;

            body.simulated = true;
            simulationEnabled = true;
            body.bodyType = RigidbodyType2D.Kinematic;
            body.gravityScale = 0f;
            body.linearVelocity = Vector2.zero;
            body.angularVelocity = 0f;

            gameObject.SetActive(true);
        }

        public void NotifyPlayerLanded(PlayerController playerController)
        {
            EnsureInitialized();

            if (CollapseState != PlatformCollapseState.Idle)
            {
                return;
            }

            CacheLandingResponders();
            for (var i = 0; i < landingResponders.Length; i++)
            {
                landingResponders[i].OnPlayerLanded(this, playerController);
            }
        }

        public bool StartCollapseCountdown(float delaySeconds, PlatformCollapseMode? collapseModeOverride = null)
        {
            EnsureInitialized();

            if (CollapseState != PlatformCollapseState.Idle)
            {
                return false;
            }

            if (collapseModeOverride.HasValue)
            {
                CollapseMode = collapseModeOverride.Value;
            }

            CollapseState = PlatformCollapseState.Triggered;
            countdownRemaining = Mathf.Max(0f, delaySeconds);
            return true;
        }

        public void SetMovementDelta(Vector2 delta)
        {
            movementDelta = delta;
        }

        public void SetSimulationEnabled(bool enabled)
        {
            EnsureInitialized();
            if (simulationEnabled == enabled) return;
            simulationEnabled = enabled;
            movementDelta = Vector2.zero;
            if (!enabled)
            {
                frozenVelocity = body.linearVelocity;
                frozenAngularVelocity = body.angularVelocity;
                body.simulated = false;
            }
            else if (CollapseState != PlatformCollapseState.Recycling && CollapseState != PlatformCollapseState.Vanished)
            {
                body.simulated = true;
                body.linearVelocity = frozenVelocity;
                body.angularVelocity = frozenAngularVelocity;
            }
        }

        public void RecycleImmediately()
        {
            EnsureInitialized();
            CollapseState = PlatformCollapseState.Recycling;
            movementDelta = Vector2.zero;
            body.simulated = false;
            simulationEnabled = false;
            body.linearVelocity = Vector2.zero;
            body.angularVelocity = 0f;
            gameObject.SetActive(false);
        }

        public PlatformRuntimeState GetRuntimeState(PlatformBehaviour currentPlatform)
        {
            EnsureInitialized();
            return new PlatformRuntimeState(
                PlatformId,
                gameObject.activeSelf,
                transform.position,
                CollapseMode,
                countdownRemaining,
                CollapseState,
                currentPlatform == this);
        }

        private void Collapse()
        {
            if (CollapseMode == PlatformCollapseMode.Vanish)
            {
                CollapseState = PlatformCollapseState.Vanished;
                recycleTimer = vanishRecycleDelay;
                boxCollider.enabled = false;
                return;
            }

            CollapseState = PlatformCollapseState.Falling;
            body.bodyType = RigidbodyType2D.Dynamic;
            body.gravityScale = fallGravityScale;
            body.linearVelocity = new Vector2(Random.Range(-1f, 1f), -1f);
            body.angularVelocity = Random.Range(-fallAngularVelocity, fallAngularVelocity);
        }

        private void EnsureInitialized()
        {
            if (initialized)
            {
                return;
            }
            
            boxCollider = GetComponent<BoxCollider2D>();
            body = GetComponent<Rigidbody2D>();

            body.bodyType = RigidbodyType2D.Kinematic;
            body.gravityScale = 0f;
            body.freezeRotation = false;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;

            initialized = true;
        }

        private void CacheLandingResponders()
        {
            landingResponders ??= GetComponents<IPlatformLandingResponder>();
        }
    }
}
