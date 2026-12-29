// Port's own stand-in for the confetti component: drives a Unity ParticleSystem from the values the scenes serialize.
using UnityEngine;

namespace ParticlePlayground
{
	public class PlaygroundParticlesC : MonoBehaviour
	{
		public bool emit;
		public int particleCount;
		public float sizeMin, sizeMax, scale = 1f;
		public Vector3 initialRotationMin3d, initialRotationMax3d, rotationSpeedMin3d, rotationSpeedMax3d;
		public float lifetime;
		public bool applyLifetimeSize;
		public AnimationCurve lifetimeSize;
		public bool applyInitialVelocity, applyInitialLocalVelocity;
		public Vector3 initialVelocityMin, initialVelocityMax, initialLocalVelocityMin, initialLocalVelocityMax;
		public Vector3 gravity; // subtracted from the velocity
		public float damping, velocityScale = 1f;
		public Gradient lifetimeColor;
		public Transform sourceTransform;
		public ParticleSystem shurikenParticleSystem;

		struct Flake
		{
			public Vector3 position, velocity, rotation, spin;
			public float size, age;
			public Color32 color;
		}

		Flake[] m_flakes;
		ParticleSystem.Particle[] m_particles;
		int m_alive, m_overwrite;

		public bool Initialized() { return m_flakes != null && shurikenParticleSystem != null; }
		public bool IsPrewarming() { return false; }

		void Awake()
		{
			if (shurikenParticleSystem == null) shurikenParticleSystem = GetComponent<ParticleSystem>();
			int capacity = Mathf.Max(particleCount, 1);
			m_flakes = new Flake[capacity];
			m_particles = new ParticleSystem.Particle[capacity];
			if (shurikenParticleSystem == null) return;
			var main = shurikenParticleSystem.main;
			main.playOnAwake = false;
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			main.startRotation3D = true;
			main.maxParticles = capacity;
			var emission = shurikenParticleSystem.emission;
			emission.enabled = false;
			var shape = shurikenParticleSystem.shape;
			shape.enabled = false;
		}

		// One burst each time the object is switched on.
		void OnEnable()
		{
			m_alive = 0;
			if (!Initialized()) return;
			shurikenParticleSystem.Clear();
			shurikenParticleSystem.Play();
			if (!emit) return;
			Transform source = sourceTransform != null ? sourceTransform : transform;
			for (int i = 0; i < particleCount; i++)
			{
				Vector3 velocity = Vector3.zero;
				if (applyInitialLocalVelocity) velocity += source.rotation * Range(initialLocalVelocityMin, initialLocalVelocityMax);
				if (applyInitialVelocity) velocity += Range(initialVelocityMin, initialVelocityMax);
				// each piece keeps one colour taken along the gradient
				Emit(source.position, velocity, lifetimeColor.Evaluate(particleCount > 1 ? i / (particleCount - 1f) : 0f));
			}
		}

		public int Emit(Vector3 position, Vector3 velocity, Color32 color)
		{
			if (!Initialized()) return -1;
			int i = m_alive < m_flakes.Length ? m_alive++ : (m_overwrite = (m_overwrite + 1) % m_flakes.Length);
			m_flakes[i] = new Flake
			{
				position = position,
				velocity = velocity,
				color = color,
				rotation = Range(initialRotationMin3d, initialRotationMax3d),
				spin = Range(rotationSpeedMin3d, rotationSpeedMax3d),
				size = Random.Range(sizeMin, sizeMax) * scale
			};
			return i;
		}

		void LateUpdate()
		{
			if (!Initialized()) return;
			float dt = Time.deltaTime;
			float keep = Mathf.Max(0f, 1f - damping * dt);
			for (int i = 0; i < m_alive; i++)
			{
				Flake f = m_flakes[i];
				f.age += dt;
				if (f.age >= lifetime)
				{
					m_flakes[i--] = m_flakes[--m_alive];
					continue;
				}
				f.velocity = (f.velocity - gravity * dt) * keep;
				f.position += f.velocity * (velocityScale * dt);
				f.rotation += f.spin * dt;
				m_flakes[i] = f;

				var p = new ParticleSystem.Particle();
				p.position = f.position;
				p.rotation3D = f.rotation;
				p.startColor = f.color;
				p.startSize = applyLifetimeSize ? f.size * lifetimeSize.Evaluate(f.age / lifetime) : f.size;
				p.startLifetime = p.remainingLifetime = 1000f; // ageing is done here
				m_particles[i] = p;
			}
			shurikenParticleSystem.SetParticles(m_particles, m_alive);
		}

		static Vector3 Range(Vector3 a, Vector3 b)
		{
			return new Vector3(Random.Range(a.x, b.x), Random.Range(a.y, b.y), Random.Range(a.z, b.z));
		}
	}
}
