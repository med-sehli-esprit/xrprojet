using UnityEngine;
using UnityEngine.AI;

namespace ChemLab
{
    /// <summary>
    /// Assistante de laboratoire (personnage Mixamo anime, AI Navigation) :
    /// elle suit l'etape indiquee par le guide, marche jusqu'au poste par la NavMesh,
    /// montre l'objet, explique (animation de parole) et applaudit chaque prerequis ou experience validee.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class LabAssistant : MonoBehaviour
    {
        private enum Mode { Idle, Clapping, Walking, Pointing, Talking }

        [SerializeField] private Animator animator;
        [SerializeField] private float standRadius = 0.95f;
        [SerializeField] private float keepFromPlayer = 0.8f;

        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int TalkId = Animator.StringToHash("Talk");
        private static readonly int PointId = Animator.StringToHash("Point");
        private static readonly int ClapId = Animator.StringToHash("Clap");

        private NavMeshAgent agent;
        private ChemistryGuide guide;
        private TMPro.TextMeshPro bubble;      // bulle de parole au-dessus de la tete
        private Transform bubbleRoot;
        private string said;
        private float bubbleUntil;
        private PreparationManager manager;
        private ChemistryRoomObjectives objectives;
        private Transform target;
        private Mode mode;
        private float until;
        private int progress = -1;
        private bool clapPending;

        public void Configure(Animator body) { animator = body; }

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (animator != null) animator.applyRootMotion = false;
            agent.speed = 1.15f; agent.acceleration = 6f; agent.angularSpeed = 400f;
            agent.stoppingDistance = 0.1f; agent.autoBraking = true;
        }

        private void Start()
        {
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 3f, NavMesh.AllAreas)) agent.Warp(hit.position);
        }

        private void Update()
        {
            if (guide == null) guide = FindAnyObjectByType<ChemistryGuide>();
            if (manager == null) manager = FindAnyObjectByType<PreparationManager>();
            if (objectives == null) objectives = FindAnyObjectByType<ChemistryRoomObjectives>();
            if (animator != null) animator.SetFloat(SpeedId, agent.velocity.magnitude, 0.12f, Time.deltaTime);
            LogState();

            // progression : un prerequis pose ou une experience terminee => bravo
            int now = Progress();
            if (progress >= 0 && now > progress) clapPending = true;
            progress = now;

            Speak(guide != null ? guide.CurrentText : null);
            UpdateBubble();
            Transform next = guide != null ? guide.CurrentTarget : null;
            if (next != target) { target = next; if (mode != Mode.Clapping) GoTo(target); }

            if (clapPending && mode != Mode.Clapping && mode != Mode.Walking)
            {
                clapPending = false; mode = Mode.Clapping; until = Time.time + 2.2f;
                agent.ResetPath(); Trigger(ClapId);
            }

            switch (mode)
            {
                case Mode.Clapping:
                    FacePlayer();
                    if (Time.time > until) GoTo(target);
                    break;
                case Mode.Walking:
                    if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.05f)
                    {
                        mode = Mode.Pointing; until = Time.time + 2.6f; Trigger(PointId);
                    }
                    break;
                case Mode.Pointing:
                    Face(target != null ? target.position : transform.position + transform.forward);
                    if (Time.time > until) { mode = Mode.Talking; until = Time.time + 3.5f; if (animator != null) animator.SetBool(TalkId, true); }
                    break;
                case Mode.Talking:
                    FacePlayer();
                    if (Time.time > until) { mode = Mode.Idle; if (animator != null) animator.SetBool(TalkId, false); }
                    break;
                default:
                    FacePlayer();
                    break;
            }
        }

        // ------------------------------------------------------------------ parole (bulle + petit son)
        /// <summary>Annonce l'etape a voix haute : texte dans une bulle et un son, a chaque nouvelle etape.</summary>
        private void Speak(string text)
        {
            if (string.IsNullOrEmpty(text) || text == said) return;
            said = text;
            EnsureBubble();
            bubble.text = text;
            bubbleUntil = Time.time + 7f;
            if (animator != null) animator.SetBool(TalkId, true);
            ChemLab.Manip.ManipAudio.Play(ChemLab.Manip.ManipAudio.Kind.Pop, transform.position + Vector3.up * 1.6f, .25f);
        }

        private void EnsureBubble()
        {
            if (bubble != null) return;
            bubbleRoot = new GameObject("Bulle de parole").transform;
            bubbleRoot.SetParent(transform, false);
            bubbleRoot.localPosition = new Vector3(0f, 2.05f, 0f);
            GameObject back = GameObject.CreatePrimitive(PrimitiveType.Quad);
            back.name = "Fond"; Destroy(back.GetComponent<Collider>());
            back.transform.SetParent(bubbleRoot, false);
            back.transform.localPosition = new Vector3(0f, 0f, .005f);
            back.transform.localScale = new Vector3(.95f, .28f, 1f);
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var mat = new Material(unlit != null ? unlit : Shader.Find("Unlit/Color"));
            Color c = new Color(.04f, .09f, .14f, 1f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c); else mat.color = c;
            back.GetComponent<Renderer>().sharedMaterial = mat;
            GameObject t = new GameObject("Texte"); t.transform.SetParent(bubbleRoot, false);
            bubble = t.AddComponent<TMPro.TextMeshPro>();
            bubble.rectTransform.sizeDelta = new Vector2(.9f, .25f);
            bubble.fontSize = .55f; bubble.enableAutoSizing = true; bubble.fontSizeMin = .25f; bubble.fontSizeMax = .6f;
            bubble.alignment = TMPro.TextAlignmentOptions.Center;
            bubble.color = new Color(.75f, 1f, .95f);
        }

        private void UpdateBubble()
        {
            if (bubbleRoot == null) return;
            bool on = Time.time < bubbleUntil;
            if (bubbleRoot.gameObject.activeSelf != on) bubbleRoot.gameObject.SetActive(on);
            if (!on) return;
            Vector3 look = bubbleRoot.position - PlayerPosition(); look.y = 0f;
            if (look.sqrMagnitude > 1e-4f) bubbleRoot.rotation = Quaternion.LookRotation(look);
        }

        private static readonly string[] StateNames = { "Idle", "Marche", "Explique", "Montre", "Applaudit" };
        private int lastState;

        // Trace des etats d'animation (verification en Play)
        private void LogState()
        {
            if (animator == null || animator.IsInTransition(0)) return;
            int hash = animator.GetCurrentAnimatorStateInfo(0).shortNameHash;
            if (hash == lastState) return;
            lastState = hash;
            foreach (string n in StateNames)
                if (Animator.StringToHash(n) == hash) { Debug.Log("[Assistante] animation : " + n); return; }
        }

        private int Progress()
        {
            int score = manager != null ? manager.ValidatedCount : 0;
            if (objectives != null)
                foreach (ChemistryRoomObjectives.Experiment e in System.Enum.GetValues(typeof(ChemistryRoomObjectives.Experiment)))
                    if (objectives.IsComplete(e)) score += 10;
            return score;
        }

        private void GoTo(Transform t)
        {
            if (animator != null) animator.SetBool(TalkId, false);
            if (t == null) { mode = Mode.Idle; if (agent.isOnNavMesh) agent.ResetPath(); return; }
            bool ok = agent.isOnNavMesh && StandPoint(t.position, out Vector3 point) && agent.SetDestination(point);
            mode = ok ? Mode.Walking : Mode.Idle;
            if (!ok) Debug.LogWarning($"[Assistante] pas de chemin vers {t.name} (sur NavMesh : {agent.isOnNavMesh})");
        }

        // A cote du poste, du cote ou se trouve l'utilisateur, sans se mettre devant lui
        private bool StandPoint(Vector3 around, out Vector3 best)
        {
            return StandPoint(around, keepFromPlayer, out best) || StandPoint(around, 0f, out best);
        }

        private bool StandPoint(Vector3 around, float minFromPlayer, out Vector3 best)
        {
            best = transform.position;
            Vector3 player = PlayerPosition();
            float bestScore = float.MaxValue; bool found = false;
            for (int i = 0; i < 12; i++)
            {
                Vector3 p = around + Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * standRadius;
                p.y = transform.position.y;   // l'objet est sur la paillasse : on cherche au niveau du sol
                if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 1.0f, NavMesh.AllAreas)) continue;
                Vector3 flat = hit.position - around; flat.y = 0f;
                if (Mathf.Abs(hit.position.y - transform.position.y) > 0.4f) continue;
                if (flat.magnitude > standRadius + 0.9f) continue;
                float toPlayer = Vector3.Distance(Flat(hit.position), Flat(player));
                if (toPlayer < minFromPlayer) continue;
                float score = toPlayer + flat.magnitude * 0.5f;
                if (score < bestScore) { bestScore = score; best = hit.position; found = true; }
            }
            return found;
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        private Vector3 PlayerPosition()
        {
            Camera cam = Camera.main;
            return cam != null ? cam.transform.position : transform.position + transform.forward * 2f;
        }

        private void FacePlayer() => Face(PlayerPosition());

        private void Face(Vector3 point)
        {
            Vector3 dir = point - transform.position; dir.y = 0f;
            if (dir.sqrMagnitude < 1e-3f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), 240f * Time.deltaTime);
        }

        private void Trigger(int id) { if (animator != null) animator.SetTrigger(id); }
    }
}
