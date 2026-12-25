using UnityEngine;

namespace ChemLab.Manip
{
    /// <summary>
    /// Materiaux partages (assets crees par l'editeur, donc conserves dans le build) et fabrique d'effets :
    /// jets, bulles, mousse, flammes, fumee, precipites.
    /// </summary>
    public sealed class ManipFX : MonoBehaviour
    {
        public static ManipFX I { get; private set; }

        [SerializeField] private Material particleAlpha;
        [SerializeField] private Material particleAdditive;
        [SerializeField] private Material particleLit;
        [SerializeField] private Material liquid;
        [SerializeField] private Material metal;
        [SerializeField] private Material stream;

        public Material ParticleAlpha => particleAlpha;
        public Material ParticleAdditive => particleAdditive;
        public Material ParticleLit => particleLit;
        public Material Liquid => liquid;
        public Material Metal => metal;
        public Material Stream => stream;

        public void Configure(Material alpha, Material additive, Material lit, Material liquidMat, Material metalMat, Material streamMat)
        {
            particleAlpha = alpha; particleAdditive = additive; particleLit = lit; liquid = liquidMat; metal = metalMat; stream = streamMat;
        }

        private void Awake() { I = this; }
        private void OnDestroy() { if (I == this) I = null; }

        /// <summary>Systeme de particules de base, sans emission (on regle ensuite).</summary>
        public static ParticleSystem Particles(string name, Transform parent, Vector3 localPosition, Material material, bool worldSpace = true)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false; main.loop = true;
            main.simulationSpace = worldSpace ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.startSpeed = 0f; main.startLifetime = 1f; main.startSize = .01f; main.maxParticles = 500;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var emission = ps.emission; emission.rateOverTime = 0f;
            var shape = ps.shape; shape.enabled = false;
            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            if (material != null) r.sharedMaterial = material;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        /// <summary>Petite flamme bleue (bec Bunsen) ou coloree.</summary>
        public static ParticleSystem Flame(Transform parent, Vector3 localPosition)
        {
            ParticleSystem ps = Particles("Flamme", parent, localPosition, I != null ? I.particleAdditive : null, false);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.18f, .32f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.35f, .55f);
            main.startSize = new ParticleSystem.MinMaxCurve(.025f, .045f);
            main.maxParticles = 300;
            var emission = ps.emission; emission.rateOverTime = 110f;
            var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 4f; shape.radius = .006f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, .15f));
            var col = ps.colorOverLifetime; col.enabled = true;
            col.color = FlameGradient(new Color(.3f, .5f, 1f));
            return ps;
        }

        public static Gradient FlameGradient(Color c)
        {
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.Lerp(c, Color.white, .35f), 0f), new GradientColorKey(c, .35f), new GradientColorKey(c * .6f, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.9f, .12f), new GradientAlphaKey(.55f, .6f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        /// <summary>Bulles qui montent dans un liquide (repere local du recipient).</summary>
        public static ParticleSystem Bubbles(Transform parent, Vector3 localPosition, float radius)
        {
            ParticleSystem ps = Particles("Bulles", parent, localPosition, I != null ? I.particleAlpha : null, false);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.5f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.03f, .09f);
            main.startSize = new ParticleSystem.MinMaxCurve(.003f, .008f);
            main.startColor = new Color(1f, 1f, 1f, .8f);
            var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = radius; shape.rotation = new Vector3(-90f, 0f, 0f);
            shape.arc = 360f;
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World; vel.x = new ParticleSystem.MinMaxCurve(0f, 0f); vel.z = new ParticleSystem.MinMaxCurve(0f, 0f); vel.y = new ParticleSystem.MinMaxCurve(.05f, .12f);
            return ps;
        }

        /// <summary>Fumee / vapeur claire.</summary>
        public static ParticleSystem Steam(Transform parent, Vector3 localPosition, Color color)
        {
            ParticleSystem ps = Particles("Vapeur", parent, localPosition, I != null ? I.particleAlpha : null);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.08f, .25f);
            main.startSize = new ParticleSystem.MinMaxCurve(.06f, .16f);
            main.startColor = color;
            var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 18f; shape.radius = .03f; shape.rotation = new Vector3(-90f, 0f, 0f);
            var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .6f, 1f, 2.2f));
            var col = ps.colorOverLifetime; col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.45f, .2f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            return ps;
        }

        /// <summary>Gerbe d'etincelles / eclaboussures (une seule fois).</summary>
        public static void Burst(Vector3 position, Color color, int count, float speed, float size, float life, float gravity = 1f, bool additive = true)
        {
            if (I == null) return;
            ParticleSystem ps = Particles("Gerbe", I.transform, Vector3.zero, additive ? I.particleAdditive : I.particleAlpha);
            ps.transform.position = position;
            var main = ps.main;
            main.loop = false; main.startLifetime = new ParticleSystem.MinMaxCurve(life * .6f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * .4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * .5f, size);
            main.startColor = color; main.gravityModifier = gravity;
            main.stopAction = ParticleSystemStopAction.Destroy;
            var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Hemisphere; shape.radius = .01f; shape.rotation = new Vector3(-90f, 0f, 0f);
            ps.Emit(count);
            ps.Play();
        }

        /// <summary>Mousse (dentifrice d'elephant) : grosses particules eclairees qui retombent et s'empilent.</summary>
        public static ParticleSystem Foam(Transform parent, Vector3 localPosition, float mouthRadius)
        {
            ParticleSystem ps = Particles("Mousse", parent, localPosition, I != null ? I.particleLit : null);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(22f, 30f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.45f, .75f);
            main.startSize = new ParticleSystem.MinMaxCurve(.05f, .095f);
            main.gravityModifier = .3f; main.maxParticles = 4500;
            var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 3f; shape.radius = mouthRadius * .8f; shape.rotation = new Vector3(-90f, 0f, 0f);
            var collision = ps.collision; collision.enabled = true; collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D; collision.dampen = .9f; collision.bounce = .02f; collision.lifetimeLoss = 0f;
            collision.radiusScale = .6f; collision.quality = ParticleSystemCollisionQuality.Medium;
            var noise = ps.noise; noise.enabled = true; noise.strength = .08f; noise.frequency = .5f;
            var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, .5f, .15f, 1.25f));
            var col = ps.colorOverLifetime; col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, .85f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            return ps;
        }

        /// <summary>Nuage de precipite qui tombe lentement dans un liquide (repere local du recipient).</summary>
        public static ParticleSystem Precipitate(Transform parent, Vector3 localPosition, float radius, Color color)
        {
            ParticleSystem ps = Particles("Precipite", parent, localPosition, I != null ? I.particleAlpha : null, false);
            var main = ps.main;
            main.loop = false; main.duration = 2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(.004f, .011f);
            main.startColor = color; main.gravityModifier = .004f; main.maxParticles = 400;
            var emission = ps.emission; emission.rateOverTime = 140f;
            var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = radius;
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World; vel.x = new ParticleSystem.MinMaxCurve(0f, 0f); vel.z = new ParticleSystem.MinMaxCurve(0f, 0f); vel.y = new ParticleSystem.MinMaxCurve(-.025f, -.008f);
            var noise = ps.noise; noise.enabled = true; noise.strength = .006f; noise.frequency = 2f;
            var col = ps.colorOverLifetime; col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .15f), new GradientAlphaKey(1f, .85f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            return ps;
        }
    }
}
