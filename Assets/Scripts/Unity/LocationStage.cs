#nullable enable
using System;
using Glinianka.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Glinianka.Unity
{
    /// <summary>
    /// Srodowisko 3D trzech lokacji (pracownia, piecownia, stanowisko malarskie) budowane w kodzie:
    /// kamera, swiatlo, podloga i proste bryly (kolo garncarskie z glina, piec z wazonem, stol malarski).
    /// Zastepuje modele FBX/glTF z Etapu II do czasu podpiecia zasobow; sceny .unity pozostaja lekkie.
    /// </summary>
    public sealed class LocationStage : MonoBehaviour
    {
        public Location CurrentLocation { get; private set; } = (Location)(-1);

        /// <summary>Srodowisko lokacji zbudowane (modul Craft stawia na kole glina zamiast bryly-zastepstwa).</summary>
        public static event Action<LocationStage>? Built;

        public static void Build(Location location) => Build(location, SceneManager.GetActiveScene());

        /// <summary>
        /// Buduje srodowisko lokacji w konkretnej scenie (targetScene). Nie zalezy od tego, ktora
        /// scena jest w tej chwili aktywna - w Unity 6.6 LoadScene(name, Single) konczy przelaczanie
        /// sceny dopiero po powrocie z wywolania, a new GameObject trafia do sceny aktywnej.
        /// </summary>
        public static void Build(Location location, Scene targetScene)
        {
            if (!targetScene.IsValid() || !targetScene.isLoaded) targetScene = SceneManager.GetActiveScene();

            // Szukamy korzenia tylko w scenie docelowej (stary korzen z poprzedniej lokacji
            // znika razem z wyładowywana scena).
            LocationStage? stage = null;
            GameObject[] roots = targetScene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name != "Glinianka.Stage") continue;
                stage = roots[i].GetComponent<LocationStage>();
                if (stage != null) break;
            }

            if (stage != null)
            {
                // Korzen juz w scenie docelowej: przebuduj tylko, gdy zmienila sie lokacja.
                if (stage.CurrentLocation == location && stage.transform.childCount > 0) return;
                stage.Apply(location);
                return;
            }

            var go = new GameObject("Glinianka.Stage");
            if (go.scene != targetScene) SceneManager.MoveGameObjectToScene(go, targetScene);
            stage = go.AddComponent<LocationStage>();
            stage.Apply(location);
            Debug.Log("[Glinianka] LocationStage zbudowany: " + location + " w scenie '" + targetScene.name + "'");
        }

        public void Apply(Location location)
        {
            CurrentLocation = location;
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Destroy(transform.GetChild(i).gameObject);
            }

            Color wall = new Color(0.32f, 0.28f, 0.25f);
            Color floor = new Color(0.35f, 0.27f, 0.20f);
            switch (location)
            {
                case Location.Pracownia: wall = new Color(0.36f, 0.30f, 0.24f); break;
                case Location.Piecownia: wall = new Color(0.22f, 0.16f, 0.14f); floor = new Color(0.28f, 0.24f, 0.22f); break;
                case Location.StanowiskoMalarskie: wall = new Color(0.30f, 0.34f, 0.38f); floor = new Color(0.40f, 0.33f, 0.25f); break;
            }

            // Kamera
            var camGo = new GameObject("Camera");
            camGo.transform.SetParent(transform, false);
            camGo.transform.position = new Vector3(0f, 1.55f, -2.6f);
            camGo.transform.LookAt(new Vector3(0f, 0.9f, 0f));
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = wall;
            cam.fieldOfView = 60f;
            camGo.tag = "MainCamera";

            // Swiatlo
            var lightGo = new GameObject("Directional Light");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;

            // Podloga
            CreatePrimitive(PrimitiveType.Plane, "Floor", new Vector3(0f, 0f, 0.5f), new Vector3(2f, 1f, 2f), floor);

            switch (location)
            {
                case Location.Pracownia:
                    CreatePrimitive(PrimitiveType.Cylinder, "Wheel", new Vector3(0f, 0.45f, 0f), new Vector3(0.9f, 0.12f, 0.9f), new Color(0.25f, 0.25f, 0.27f));
                    CreatePrimitive(PrimitiveType.Sphere, "Clay", new Vector3(0f, 0.78f, 0f), new Vector3(0.48f, 0.62f, 0.48f), new Color(0.71f, 0.40f, 0.18f));
                    CreatePrimitive(PrimitiveType.Cube, "Shelf", new Vector3(-1.8f, 1.0f, 1.4f), new Vector3(1.6f, 0.08f, 0.4f), new Color(0.45f, 0.33f, 0.22f));
                    break;
                case Location.Piecownia:
                    CreatePrimitive(PrimitiveType.Cube, "Kiln", new Vector3(0f, 1.0f, 0.6f), new Vector3(1.7f, 2.0f, 1.5f), new Color(0.55f, 0.24f, 0.16f));
                    CreatePrimitive(PrimitiveType.Cube, "KilnDoor", new Vector3(0f, 0.9f, -0.18f), new Vector3(0.7f, 0.9f, 0.06f), new Color(0.12f, 0.10f, 0.10f));
                    CreatePrimitive(PrimitiveType.Cylinder, "Vase", new Vector3(0f, 0.55f, -0.9f), new Vector3(0.36f, 0.5f, 0.36f), new Color(0.85f, 0.80f, 0.72f));
                    break;
                case Location.StanowiskoMalarskie:
                    CreatePrimitive(PrimitiveType.Cube, "Table", new Vector3(0f, 0.45f, 0f), new Vector3(1.7f, 0.08f, 1.0f), new Color(0.50f, 0.36f, 0.22f));
                    CreatePrimitive(PrimitiveType.Cylinder, "Vase", new Vector3(0f, 0.80f, 0f), new Vector3(0.40f, 0.5f, 0.40f), new Color(0.72f, 0.32f, 0.20f));
                    CreatePrimitive(PrimitiveType.Cube, "Easel", new Vector3(0f, 1.2f, 1.5f), new Vector3(1.2f, 0.9f, 0.06f), new Color(0.82f, 0.80f, 0.74f));
                    break;
            }

            Built?.Invoke(this);
        }

        private GameObject CreatePrimitive(PrimitiveType type, string name, Vector3 position, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(transform, false);
            go.transform.position = position;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            if (renderer != null) renderer.material.color = color;
            return go;
        }
    }
}
