using System;
using System.Collections;
using System.Linq;
using System.Threading.Tasks;
using Comfort.Common;
using Diz.Jobs;
using EFT;
using EFT.AssetsManager;
using EFT.CameraControl;
using EFT.InventoryLogic;
using UnityEngine;

namespace Floppa
{
    // Shows the food in front of him while he eats it
    internal static class FoodShow
    {
        // Matches the eating sound once it is loaded
        public static float Duration = 1.8f;

        public static IEnumerator Play(Item item, FloppaPet pet, Action onStart, Action done)
        {
            GameObject food = null;
            Task load = null;
            try
            {
                if (Singleton<ObjectsFactory>.Instantiated)
                    load = Singleton<ObjectsFactory>.Instance.LoadBundlesAndCreatePools(
                        ObjectsFactory.PoolsCategory.Raid, ObjectsFactory.AssemblyType.Local,
                        item.Template.AllResources.ToArray(), JobYieldPriority.General, null, ObjectsFactory.DefaultCancellationToken);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Food model load failed " + e.Message); }

            float started = Time.time;
            while (load != null && !load.IsCompleted && Time.time - started < 3f) yield return null;

            if (load != null && load.IsCompleted && !load.IsFaulted && pet != null)
            {
                try { food = Spawn(item, pet); }
                catch (Exception e) { Plugin.Log.LogWarning("Food model spawn failed " + e.Message); }
            }
            if (pet != null) pet.EatingUntil = Time.time + Duration;
            onStart?.Invoke();

            float t = 0f;
            var baseScale = food != null ? food.transform.localScale : Vector3.one;
            while (t < Duration && pet != null)
            {
                t += Time.deltaTime;
                if (food != null)
                {
                    // Shrinks in bites
                    float bites = Mathf.Floor(t / Duration * 4f) / 4f;
                    float wobble = 1f + Mathf.Sin(t * 24f) * 0.04f;
                    food.transform.localScale = baseScale * Mathf.Max(0.05f, 1f - bites) * wobble;
                }
                yield return null;
            }

            if (food != null) AssetPoolObject.ReturnToPool(food, true);
            done?.Invoke();
        }

        private static GameObject Spawn(Item item, FloppaPet pet)
        {
            var go = Singleton<ObjectsFactory>.Instance.CreateLootPrefab(item, ECameraType.Default, null);
            if (go == null) return null;

            // Just a prop
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) { rb.isKinematic = true; rb.detectCollisions = false; }
            go.SetActive(true);

            var root = pet.transform;
            var renderers = go.GetComponentsInChildren<Renderer>();
            go.transform.rotation = Quaternion.LookRotation(root.right, Vector3.up);
            go.transform.position = root.position;
            var bounds = renderers.Length > 0 ? renderers[0].bounds : new Bounds(go.transform.position, Vector3.one * 0.1f);
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);

            // Sit on the floor just in front of his face
            float reach = pet.HalfSize + bounds.extents.magnitude * 0.6f + 0.03f;
            var target = root.position + root.forward * reach;
            go.transform.position += target - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            return go;
        }
    }
}
