#nullable enable
using System;
using Glinianka.Core;
using Glinianka.Craft;
using Glinianka.Shared;
using UnityEngine;

namespace Glinianka.CraftView
{
    /// <summary>
    /// Widok modulu Craft w scenie: stawia glina na kole w pracowni (zamiast bryly-zastepstwa z LocationStage),
    /// obraca siatke razem z kolem, pokazuje glowice narzedzia i daje poze narzedzia:
    /// w goglach z kontrolera, w edytorze bez gogli - z myszy.
    /// <para>
    /// Uklad "ClayRoot" = uklad glowicy kola z modulu Craft (srodek glowicy, os Y w gore, metry). Poza VR jest
    /// powiekszony (<see cref="PreviewScale"/>), zeby glina byla widoczna z kamery podgladu LocationStage.
    /// </para>
    /// <para>
    /// Sterowanie w edytorze: mysz = polozenie narzedzia (plaszczyzna przez os kola), LPM lub Shift = docisk (RT),
    /// Ctrl = magnes (LT), G = doklej gline (RG), W/S = obroty kola, kolko myszy = rozmiar, 1-4 = narzedzie.
    /// </para>
    /// </summary>
    public sealed class CraftPresenter : MonoBehaviour
    {
        /// <summary>Powiekszenie gliny poza VR (kamera podgladu stoi ~2.6 m od kola).</summary>
        public float PreviewScale = 3f;

        /// <summary>Kolor gliny (surowa, mokra).</summary>
        public Color ClayColor = new Color(0.71f, 0.40f, 0.18f);

        /// <summary>
        /// Uklad sledzenia gogli (np. TrackingSpace z OVRCameraRig). Pusty = poza kontrolera jest juz w ukladzie swiata.
        /// </summary>
        public Transform? TrackingSpace;

        private CraftModule? _module;
        private Transform? _clayRoot;
        private Transform? _clayMesh;
        private Transform? _tool;
        private Renderer? _toolRenderer;
        private bool _hasPose;

        public CraftModule? Module => _module;
        public Transform? ClayRoot => _clayRoot;
        public Transform? ClayMesh => _clayMesh;
        public Transform? ToolHead => _tool;
        public Renderer? ToolRenderer => _toolRenderer;

        /// <summary>Kolory glowicy narzedzia: przyciagnieta magnesem / w kontakcie z glina / w powietrzu.</summary>
        public static readonly Color SnappedColor = new Color(0.35f, 0.6f, 1f);
        public static readonly Color ContactColor = new Color(1f, 0.6f, 0.2f);
        public static readonly Color IdleColor = new Color(0.9f, 0.9f, 0.9f);

        /// <summary>Srednica glowicy w S6 (centrowanie: dlonie, nie narzedzie).</summary>
        public const float CenteringHandDiameter = 0.02f;

        /// <summary>Czy gogle sa aktywne (wtedy poza z kontrolera, bez powiekszenia).</summary>
        public static bool IsXrActive
        {
            get
            {
                try { return UnityEngine.XR.XRSettings.isDeviceActive; }
                catch (Exception) { return false; }
            }
        }

        public void Bind(CraftModule module)
        {
            _module = module;
        }

        /// <summary>
        /// Wolane po zbudowaniu lokacji (LocationStage). W pracowni podmienia bryle-zastepstwo na siatke gliny.
        /// </summary>
        public void AttachToStage(Transform stage, Location location)
        {
            _clayRoot = null;
            _clayMesh = null;
            _tool = null;
            if (_module == null || location != Location.Pracownia) return;

            Transform? wheel = FindNewestChild(stage, "Wheel");
            Transform? placeholder = FindNewestChild(stage, "Clay");
            if (wheel == null)
            {
                Debug.LogWarning("[Glinianka][Craft] Brak kola 'Wheel' w pracowni - glina nie zostanie pokazana.");
                return;
            }

            var root = new GameObject("Glinianka.ClayRoot").transform;
            root.SetParent(stage, false);
            // prymityw Cylinder ma wysokosc 2 jednostek: gorna powierzchnia = srodek + scale.y
            root.position = wheel.position + Vector3.up * wheel.lossyScale.y;
            root.rotation = Quaternion.identity;
            root.localScale = Vector3.one * (IsXrActive ? 1f : PreviewScale);
            _clayRoot = root;

            Material clayMaterial = CreateMaterial(placeholder, ClayColor);
            if (placeholder != null) placeholder.gameObject.SetActive(false);

            var meshGo = new GameObject("ClayMesh");
            meshGo.transform.SetParent(root, false);
            meshGo.AddComponent<MeshFilter>();
            meshGo.AddComponent<MeshRenderer>();
            meshGo.AddComponent<ClayMeshView>().Bind(_module.Profile, clayMaterial);
            _clayMesh = meshGo.transform;

            var toolGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            toolGo.name = "ToolHead";
            Collider? col = toolGo.GetComponent<Collider>();
            if (col != null) Destroy(col);
            toolGo.transform.SetParent(root, false);
            _toolRenderer = toolGo.GetComponent<Renderer>();
            if (_toolRenderer != null) _toolRenderer.material = CreateMaterial(placeholder, Color.white);
            toolGo.SetActive(false);
            _tool = toolGo.transform;

            Debug.Log("[Glinianka][Craft] Glina na kole: " + root.position + ", skala " + root.localScale.x);
        }

        /// <summary>
        /// Uzupelnia wejscie z kontrolerow o poze narzedzia (uklad glowicy kola) i obsluge myszy w edytorze.
        /// </summary>
        /// <param name="input">wejscie z CraftInputMapper (bez pozy)</param>
        /// <param name="controllerPosition">pozycja prawego kontrolera w ukladzie sledzenia</param>
        public CraftInput ApplyPose(CraftInput input, Vector3 controllerPosition)
        {
            _hasPose = false;
            if (_module == null || _clayRoot == null) return input;

            Vector3 world;
            if (IsXrActive)
            {
                world = TrackingSpace != null ? TrackingSpace.TransformPoint(controllerPosition) : controllerPosition;
            }
            else
            {
                if (!TryMouse(out world, out bool mouseHeld)) return input;
                if (mouseHeld) input.Pressure = 1f;
                HandleEditorKeys(ref input);
            }
            return ApplyWorldPose(input, world);
        }

        /// <summary>
        /// Ustawia poze narzedzia z punktu w ukladzie swiata (przeliczonego do ukladu glowicy kola).
        /// Bez gliny na kole (inna lokacja) zwraca wejscie bez zmian.
        /// </summary>
        public CraftInput ApplyWorldPose(CraftInput input, Vector3 world)
        {
            _hasPose = false;
            if (_module == null || _clayRoot == null) return input;
            Vector3 local = _clayRoot.InverseTransformPoint(world);
            input.HasPose = true;
            input.ToolPosition = new System.Numerics.Vector3(local.x, local.y, local.z);
            _hasPose = true;
            return input.Normalized();
        }

        /// <summary>Kolor glowicy: magnes ma pierwszenstwo przed kontaktem.</summary>
        public static Color ToolColor(bool snapped, bool inContact) =>
            snapped ? SnappedColor : (inContact ? ContactColor : IdleColor);

        /// <summary>
        /// Punkt pod kursorem: promien z kamery przeciety z pionowa plaszczyzna przez os kola (<paramref name="axisPoint"/>),
        /// zwrocona do kamery. False, gdy promien jest rownolegly do plaszczyzny albo biegnie od niej.
        /// </summary>
        public static bool ScreenToWheelPlane(Camera cam, Vector2 screenPoint, Vector3 axisPoint, out Vector3 world)
        {
            world = Vector3.zero;
            Vector3 normal = -cam.transform.forward;
            normal.y = 0f;
            if (normal.sqrMagnitude < 1e-6f) normal = Vector3.back;
            var plane = new Plane(normal.normalized, axisPoint);
            Ray ray = cam.ScreenPointToRay(screenPoint);
            if (!plane.Raycast(ray, out float enter)) return false;
            world = ray.GetPoint(enter);
            return true;
        }

        private void LateUpdate()
        {
            if (_module == null || _clayRoot == null || _clayMesh == null) return;

            // siatka obraca sie z kolem (kat profilu rosnie od +X do +Z, a dodatni obrot Unity wokol Y idzie od +X do -Z)
            _clayMesh.localRotation = Quaternion.Euler(0f, -_module.Wheel.Angle * Mathf.Rad2Deg, 0f);
            // "bicie" niewycentrowanej bryly
            System.Numerics.Vector2 offsetMm = _module.Wheel.AxisOffsetMm;
            _clayMesh.localPosition = new Vector3(offsetMm.X, 0f, offsetMm.Y) * 0.001f;

            UpdateTool();
        }

        private void UpdateTool()
        {
            if (_tool == null || _module == null) return;
            StateId phase = _module.Phase;
            bool visible = _hasPose && (phase == StateId.S6 || phase == StateId.S7);
            if (_tool.gameObject.activeSelf != visible) _tool.gameObject.SetActive(visible);
            if (!visible) return;

            System.Numerics.Vector3 c = _module.ToolCenter;
            _tool.localPosition = new Vector3(c.X, c.Y, c.Z);
            float diameter = phase == StateId.S7 ? 2f * _module.Tool.Radius : CenteringHandDiameter;
            _tool.localScale = Vector3.one * diameter;

            if (_toolRenderer != null) _toolRenderer.material.color = ToolColor(_module.ToolSnapped, _module.InContact);
        }

        /// <summary>Mysz: promien z kamery przeciety z pionowa plaszczyzna przez os kola, zwrocona do kamery.</summary>
        private bool TryMouse(out Vector3 world, out bool held)
        {
            world = Vector3.zero;
            held = false;
            Camera? cam = Camera.main;
            if (cam == null || _clayRoot == null) return false;
            try
            {
                if (!ScreenToWheelPlane(cam, UnityEngine.Input.mousePosition, _clayRoot.position, out world)) return false;
                held = UnityEngine.Input.GetMouseButton(0);
                return true;
            }
            catch (InvalidOperationException)
            {
                return false; // Legacy Input Manager wylaczony
            }
        }

        /// <summary>Edytor: 1-4 wybor narzedzia formujacego, kolko myszy - rozmiar.</summary>
        private void HandleEditorKeys(ref CraftInput input)
        {
            if (_module == null) return;
            try
            {
                ToolType? pick = null;
                if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha1)) pick = ToolType.Petla;
                else if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha2)) pick = ToolType.Rylec;
                else if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha3)) pick = ToolType.Gladzik;
                else if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha4)) pick = ToolType.Waleczek;
                if (pick.HasValue)
                {
                    _module.SetToolConfig(new ToolConfig { Tool = pick.Value, Size = _module.Tool.Size });
                    Debug.Log("[Glinianka][Craft] Narzedzie: " + pick.Value);
                }

                float scroll = UnityEngine.Input.mouseScrollDelta.y;
                if (Mathf.Abs(scroll) > 0.01f) input.SizeStick = Mathf.Clamp(scroll * 4f, -1f, 1f);
            }
            catch (InvalidOperationException)
            {
                // Legacy Input Manager wylaczony.
            }
        }

        /// <summary>
        /// Material na bazie materialu bryly-zastepstwa (ten sam shader, ktory na pewno jest w buildzie);
        /// awaryjnie Standard.
        /// </summary>
        private static Material CreateMaterial(Transform? template, Color color)
        {
            Material? baseMaterial = null;
            if (template != null)
            {
                Renderer? r = template.GetComponent<Renderer>();
                if (r != null) baseMaterial = r.sharedMaterial;
            }
            Material m = baseMaterial != null ? new Material(baseMaterial) : new Material(Shader.Find("Standard"));
            m.color = color;
            return m;
        }

        /// <summary>
        /// LocationStage.Apply niszczy stare dzieci przez Destroy (z opoznieniem do konca klatki), wiec w tej samej klatce
        /// istnieja jeszcze stare obiekty o tych samych nazwach. Bierzemy najnowszy (ostatni) obiekt o danej nazwie.
        /// </summary>
        private static Transform? FindNewestChild(Transform parent, string name)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Transform child = parent.GetChild(i);
                if (child.name == name) return child;
            }
            return null;
        }
    }
}
