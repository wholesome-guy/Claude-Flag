using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>Keeps a few enemy ships around the player, replacing sunk ones.</summary>
    public class EnemySpawner : MonoBehaviour
    {
        public int maxEnemies = 3;
        public float spawnDistanceMin = 220f, spawnDistanceMax = 340f;
        public float respawnDelay = 12f;

        readonly List<Health> enemies = new();
        Transform player;
        float nextSpawn;

        void Start()
        {
            var p = FindAnyObjectByType<PlayerShipInput>();
            if (p) player = p.transform;
            for (int i = 0; i < maxEnemies; i++) Spawn();
            nextSpawn = Time.time + respawnDelay;
        }

        void Update()
        {
            enemies.RemoveAll(h => h == null || h.IsDead);
            if (enemies.Count >= maxEnemies)
            {
                nextSpawn = Time.time + respawnDelay;
                return;
            }
            if (Time.time >= nextSpawn)
            {
                Spawn();
                nextSpawn = Time.time + respawnDelay;
            }
        }

        void Spawn()
        {
            Vector3 c = player ? player.position : transform.position;
            Vector2 r = Random.insideUnitCircle.normalized * Random.Range(spawnDistanceMin, spawnDistanceMax);
            Vector3 pos = new Vector3(c.x + r.x, OceanWaves.SeaLevel, c.z + r.y);
            var rot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            var go = ShipFactory.CreateEnemy(pos, rot);
            enemies.Add(go.GetComponent<Health>());
        }
    }
}
