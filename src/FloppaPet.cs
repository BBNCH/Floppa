using EFT.Interactive;
using UnityEngine;

namespace Floppa
{
    // Lets the F menu target the floppa
    internal class FloppaInteractable : InteractableObject
    {
    }

    // Wanders near home and stops to look at you while you interact
    internal class FloppaPet : MonoBehaviour
    {
        public float Brightness = 1f;
        public bool Wander = true;
        public float WanderRadius = 5f;
        public float MoveSpeed = 0.6f;
        public float HeightOffset;
        public Vector3 Home;
        public Transform Player;
        public bool Interacting;
        public float Volume = 0.8f;
        public float EatingUntil;

        private FloppaState _state;
        private Transform _body;
        private MeshRenderer _renderer;
        private MaterialPropertyBlock _block;
        private BoxCollider _hitbox, _blocker;
        private Collider[] _own;

        private float _half;
        private bool _moving;
        private Vector3 _target;
        private float _nextDecision;
        private float _moveStarted;
        private float _idleYaw;
        private bool _hasIdleYaw;

        private static int _obstacleMask;
        public static int ObstacleMask => _obstacleMask;

        public float HalfSize => _half;
        public bool Eating => Time.time < EatingUntil;
        public Vector3 Center => transform.position + Vector3.up * _half;
        public bool IsMoving => _moving;
        public Renderer Renderer => _renderer;
        public AudioSource Audio { get; private set; }

        public void Init(Mesh mesh, Material[] materials, FloppaState state, int visualLayer)
        {
            _state = state;

            var body = new GameObject("Body");
            body.layer = visualLayer;
            body.transform.SetParent(transform, false);
            body.AddComponent<MeshFilter>().sharedMesh = mesh;
            _renderer = body.AddComponent<MeshRenderer>();
            _renderer.sharedMaterials = materials;
            _body = body.transform;
            _block = new MaterialPropertyBlock();

            int interactive = LayerMask.NameToLayer("Interactive");
            var hit = new GameObject("Hitbox");
            hit.layer = interactive >= 0 ? interactive : 0;
            hit.transform.SetParent(transform, false);
            _hitbox = hit.AddComponent<BoxCollider>();

            int solid = LayerMask.NameToLayer("LowPolyCollider");
            if (solid < 0) solid = 0;
            var block = new GameObject("Blocker");
            block.layer = solid;
            block.transform.SetParent(transform, false);
            _blocker = block.AddComponent<BoxCollider>();

            var rb = gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            Audio = gameObject.AddComponent<AudioSource>();
            Audio.playOnAwake = false;
            // 2d with our own falloff since 3d sources stay silent in the hideout
            Audio.spatialBlend = 0f;

            gameObject.AddComponent<FloppaInteractable>();
            _own = GetComponentsInChildren<Collider>();

            if (_obstacleMask == 0)
            {
                _obstacleMask = Physics.DefaultRaycastLayers;
                foreach (var name in new[] { "Interactive", "Loot", "Deadbody", "Triggers", "Water", "UI" })
                {
                    int l = LayerMask.NameToLayer(name);
                    if (l >= 0) _obstacleMask &= ~(1 << l);
                }
            }

            _half = state.CurrentStage.HalfSize;
            _nextDecision = Time.time + Random.Range(2f, 5f);
            UpdateColliders();
        }

        public void StopMoving()
        {
            _moving = false;
            _nextDecision = Time.time + Random.Range(3f, 8f);
        }

        private void Update()
        {
            _half = Mathf.MoveTowards(_half, _state.CurrentStage.HalfSize, Time.deltaTime * 0.05f);

            if (Player != null)
            {
                float d = Vector3.Distance(Player.position, transform.position);
                Audio.volume = Volume * Mathf.Clamp01(1f - (d - 1.5f) / 16.5f);
            }

            if (Eating)
            {
                if (_moving) StopMoving();
                _hasIdleYaw = false;
            }
            else if (Interacting && Player != null)
            {
                if (_moving) StopMoving();
                _hasIdleYaw = false;
                Face(Player.position, 160f);
            }
            else if (_moving) Move();
            else Think();

            Animate();
            UpdateColliders();
            Tint();
        }

        private void Think()
        {
            if (_hasIdleYaw)
            {
                var want = Quaternion.Euler(0f, _idleYaw, 0f);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, want, 45f * Time.deltaTime);
            }
            if (Time.time < _nextDecision) return;
            _nextDecision = Time.time + Random.Range(4f, 12f);

            // Sometimes he just sits
            if (!Wander || Random.value < 0.3f)
            {
                _idleYaw = transform.eulerAngles.y + Random.Range(-70f, 70f);
                _hasIdleYaw = true;
                return;
            }

            if (TryPickTarget(out var t))
            {
                _target = t;
                _moving = true;
                _hasIdleYaw = false;
                _moveStarted = Time.time;
            }
        }

        private bool TryPickTarget(out Vector3 target)
        {
            for (int i = 0; i < 10; i++)
            {
                var offset = Random.insideUnitCircle * WanderRadius;
                var candidate = Home + new Vector3(offset.x, 0f, offset.y);
                if (FlatDistance(candidate, transform.position) < 0.8f) continue;
                if (!GroundAt(candidate, transform.position.y, out var ground)) continue;
                if (PathBlocked(transform.position, ground)) continue;
                target = ground;
                return true;
            }
            target = default;
            return false;
        }

        private void Move()
        {
            var pos = transform.position;
            var to = _target - pos;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist < 0.08f || Time.time - _moveStarted > 25f)
            {
                StopMoving();
                return;
            }

            var dir = to / dist;
            Face(pos + dir, 150f);
            if (Vector3.Angle(transform.forward, dir) > 35f) return; // Turn before walking

            float speed = MoveSpeed * Mathf.Lerp(0.8f, 1.3f, _half / 0.75f);
            float step = Mathf.Min(dist, speed * Time.deltaTime);
            var next = pos + dir * step;

            if (PathBlocked(pos, next + dir * (_half * 0.5f)) || !GroundAt(next, pos.y, out var ground))
            {
                StopMoving();
                return;
            }
            transform.position = ground;
        }

        private void Face(Vector3 worldPoint, float degPerSec)
        {
            var to = worldPoint - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude < 0.0001f) return;
            var want = Quaternion.LookRotation(to.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, degPerSec * Time.deltaTime);
        }

        private bool GroundAt(Vector3 point, float currentY, out Vector3 ground) => FloorAt(point, currentY, 0.3f, out ground);

        // Floor on the same level with the visible mesh preferred over rough collision
        public bool FloorAt(Vector3 point, float currentY, float maxStep, out Vector3 ground)
        {
            ground = point;
            if (!FloorHit(point, currentY, out var hit)) return false;
            ground = hit.point;
            return Mathf.Abs(ground.y - currentY) < maxStep && Vector3.Angle(Vector3.up, hit.normal) < 35f;
        }

        private bool FloorHit(Vector3 point, float currentY, out RaycastHit best)
        {
            var origin = new Vector3(point.x, currentY + 0.45f, point.z);
            var hits = Physics.RaycastAll(origin, Vector3.down, 1.2f, ObstacleMask, QueryTriggerInteraction.Ignore);
            best = default;
            bool found = false;
            foreach (var h in hits)
            {
                if (IsOwn(h.collider) || (found && h.distance >= best.distance)) continue;
                best = h;
                found = true;
            }
            if (!found) return false;
            int visual = LayerMask.NameToLayer("HighPolyCollider");
            foreach (var h in hits)
            {
                if (IsOwn(h.collider) || h.collider.gameObject.layer != visual) continue;
                if (Mathf.Abs(h.point.y - best.point.y) < 0.08f && h.distance > best.distance) best = h;
            }
            return true;
        }

        public string DescribeFloor()
        {
            if (!FloorHit(transform.position, transform.position.y, out var hit)) return "none found";
            return $"layer {LayerMask.LayerToName(hit.collider.gameObject.layer)} y {hit.point.y:0.000}, he is at y {transform.position.y:0.000}";
        }

        private bool PathBlocked(Vector3 from, Vector3 to)
        {
            float r = Mathf.Max(0.06f, _half * 0.85f);
            var a = from + Vector3.up * (r + 0.08f);
            var b = to + Vector3.up * (r + 0.08f);
            var d = b - a;
            float len = d.magnitude;
            if (len < 0.001f) return false;
            foreach (var h in Physics.SphereCastAll(a, r, d / len, len, _obstacleMask, QueryTriggerInteraction.Ignore))
                if (!IsOwn(h.collider)) return true;
            return false;
        }

        private bool IsOwn(Collider c)
        {
            foreach (var o in _own)
                if (o == c) return true;
            return false;
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        private void Animate()
        {
            // Breathing
            float b = Mathf.Sin(Time.time * 2.2f) * 0.02f;
            var scale = new Vector3(1f + b, 1f - b, 1f + b);
            float lift = 0f;
            if (Eating)
            {
                // Chomping
                float chomp = Mathf.Abs(Mathf.Sin(Time.time * 12f));
                scale.y *= 1f - chomp * 0.08f;
                scale.x *= 1f + chomp * 0.04f;
                scale.z *= 1f + chomp * 0.04f;
            }
            else if (_moving)
            {
                // Walking bounce
                float phase = Mathf.Abs(Mathf.Sin((Time.time - _moveStarted) * 7f));
                lift = phase * 0.18f * _half * 2f;
                scale.y *= 1f + phase * 0.06f;
                scale.x *= 1f - phase * 0.03f;
                scale.z *= 1f - phase * 0.03f;
            }
            _body.localScale = scale * _half;
            _body.localPosition = new Vector3(0f, HeightOffset + lift, 0f);
        }

        private void UpdateColliders()
        {
            float s = _half * 2f;
            _blocker.size = new Vector3(s, s, s);
            _blocker.center = new Vector3(0f, _half + HeightOffset, 0f);
            float hs = Mathf.Max(0.4f, s * 1.15f);
            _hitbox.size = new Vector3(hs, Mathf.Max(0.4f, s * 1.4f), hs);
            _hitbox.center = new Vector3(0f, _hitbox.size.y * 0.5f + HeightOffset, 0f);
        }

        private void Tint()
        {
            var c = Color.white * Brightness;
            c.a = 1f;
            _renderer.GetPropertyBlock(_block);
            _block.SetColor("_Color", c);
            _renderer.SetPropertyBlock(_block);
        }
    }
}
