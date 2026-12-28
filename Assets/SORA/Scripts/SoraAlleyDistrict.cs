using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Sora.AfterTheRain.Demo
{
    // World coordinates in metres. glTFast mirrors X, the exported fronts point down +Z.
    internal sealed class SoraAlleyDistrict
    {
        public const string RootName = "SORA Three.js District";
        public bool Local { get; private set; }
        readonly Dictionary<string, GameObject> parts = new();
        readonly List<Vector3> poles = new();
        readonly List<Vector3> drops = new();
        static readonly float[] widths = { 7.7f, 8.8f, 6.8f, 9.2f };
        static readonly float[] gates = { 1.94f, -2.57f, -1.59f, -2.78f };
        static readonly Color amber = new(1, .62f, .31f);
        readonly Material plaster = Resources.Load<Material>("Alley/Plaster");
        readonly Material cedar = Resources.Load<Material>("Alley/Cedar");
        readonly Material block = Resources.Load<Material>("Alley/Block");
        readonly Material halo = Resources.Load<Material>("Alley/LightHalo");
        readonly Material beamHalo = Resources.Load<Material>("Alley/HeadlightHalo");
        readonly Material shade = Resources.Load<Material>("Alley/CarShadow");
        int lots;
        string currentLotId;

        static string ExtractLotId(string label)
        {
            if (string.IsNullOrEmpty(label)) return null;
            int idx = label.IndexOf("_Lot_", System.StringComparison.Ordinal);
            if (idx >= 0) return label.Substring(idx + 5);
            if (label.StartsWith("Lot_", System.StringComparison.Ordinal)) return label.Substring(4);
            return null;
        }

        public static SoraAlleyDistrict Load(bool local)
        {
            var alley = new SoraAlleyDistrict { Local = local };
            if (!alley.cedar || !alley.block || !alley.plaster || !alley.halo || !alley.beamHalo || !alley.shade) return null;
            foreach (var part in Resources.LoadAll<GameObject>("Alley/Prefabs")) alley.parts.Add(part.name, part);
            foreach (string id in new[] { "HouseA", "HouseB", "HouseC", "HouseD", "Roof", "Window", "Balcony",
                "Pole", "WireSpan", "ServiceDrop", "Streetlight", "DrainRun", "Manhole", "Car", "Bike", "Pine",
                "Broadleaf", "FlowerPot", "Planter", "Pot", "Shrub", "Fence", "Gate", "AC", "NoticeBoard", "Mirror", "Siding" })
                if (!alley.parts.ContainsKey(id)) return null;
            return alley;
        }

        Transform Place(Transform root, string id, Vector3 at, Vector3 forward, float scale = 1)
        {
            var t = Object.Instantiate(parts[id], at, Quaternion.LookRotation(forward), root).transform;
            t.name = id;
            t.localScale = Vector3.one * scale;
            bool noShadow = id is "Shrub" or "FlowerPot" or "Planter" or "Pot" or "DrainRun" or "Manhole" or "WireSpan" or "ServiceDrop" or "Mirror";
            bool detailLayer = noShadow || id is "Bike" or "AC" or "NoticeBoard";
            if (noShadow || detailLayer)
            {
                foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (noShadow) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    if (detailLayer && r.GetComponent<Collider>() == null)
                        r.gameObject.layer = SoraRainReflection.DetailVisualLayer;
                }
            }
            if (!string.IsNullOrEmpty(currentLotId)) SoraZoningTag.AttachLot(t.gameObject, currentLotId);
            return t;
        }

        internal static void ParkingShadow(Transform group, Vector3 at, float dx, float dz)
        {
            var shadow = Card(group, Resources.Load<Material>("Alley/CarShadow"), at);
            shadow.localRotation = Quaternion.Euler(90, 0, 0);
            shadow.localScale = new Vector3(dx * 1.5f, dz * 1.52f, 1);
        }

        static Transform Card(Transform parent, Material material, Vector3 local)
        {
            var go = new GameObject(material.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go.transform;
        }

        static Light Spill(Transform root, Vector3 at, Color color, float intensity, float range)
        {
            var lamp = new GameObject("Spill").AddComponent<Light>();
            lamp.transform.SetParent(root, false);
            lamp.transform.position = at;
            lamp.type = LightType.Point;
            lamp.shadows = LightShadows.None;
            lamp.color = color;
            lamp.range = range;
            lamp.intensity = intensity;
            return lamp;
        }

        public void House(Transform root, string label, Vector3 center, Vector3 face, float width, float depth)
        {
            int i = lots++ % widths.Length;
            if (label.StartsWith("Lot_B09-") && SoraCityFrontages.Available) i = (i + 2) % widths.Length;
            var lot = SoraZoningRuntime.Placement(ExtractLotId(label));
            if (lot != null && lot.Model.Length == 6 && lot.Model.StartsWith("House") && lot.Model[5] is >= 'A' and <= 'D')
                i = lot.Model[5] - 'A';
            currentLotId = ExtractLotId(label);
            var house = Place(root, "House" + (char)('A' + i), center, face);
            house.name += "_" + label;
            house.localScale = new Vector3(width / widths[i], 1, depth / 10);
            if (lot != null)
            {
                if (lot.Model == "House" + (char)('A' + i)) SoraZoningRuntime.FitLot(house, lot, null);
                else SoraZoningRuntime.FitPortable(house, lot);
                SoraZoningRuntime.OpenGate(house, lot);
            }
            var door = house.TransformPoint(new Vector3(gates[i], 1.88f, 4.2f));
            Spill(house, door, amber, 3.6f, 4.9f);
            if (lot == null || Local && lot.BlockId == "B03") Garden(root, center, face, width, depth, gates[i] > 0 ? -1 : 1);
            else drops.Add(house.position + Vector3.up * 4.63f);
            currentLotId = null;
        }

        // Preserve every local shop, door and floor. Fit trim to wall bounds, not the wider collision lot.
        public void Dress(Transform house, Vector3 face, float width, float depth, Vector3 garden)
        {
            lots++;
            currentLotId = ExtractLotId(house.name);
            Transform root = house.parent;
            Bounds walls = default;
            var renderers = house.GetComponentsInChildren<MeshRenderer>();
            foreach (var r in renderers)
            {
                if (!r.name.Contains("House_Wall")) continue;
                if (walls.size == Vector3.zero) walls = r.bounds;
                else walls.Encapsulate(r.bounds);
                if (r.sharedMaterials.Length == 1) r.sharedMaterial = lots % 3 == 0 ? cedar : plaster;
            }
            if (walls.size.y < 3) { currentLotId = null; return; }
            Vector3 side = Vector3.Cross(Vector3.up, face);
            float front = Mathf.Abs(Vector3.Dot(walls.extents, face));
            float span = Mathf.Abs(Vector3.Dot(walls.extents, side));
            Vector3 center = new(walls.center.x, 0, walls.center.z);
            // Some local kits include antenna vertices below the first floor. Support the actual wall base.
            float height = Mathf.Max(.19f, walls.min.y + .08f);
            var baseWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            baseWall.name = "Masonry plinth";
            baseWall.transform.SetParent(root, false);
            baseWall.transform.position = center + Vector3.up * (height * .5f - .01f);
            baseWall.transform.localScale = new Vector3(walls.size.x + .1f, height, walls.size.z + .1f);
            baseWall.GetComponent<MeshRenderer>().sharedMaterial = block;
            if (!string.IsNullOrEmpty(currentLotId)) SoraZoningTag.AttachLot(baseWall, currentLotId);
            var collider = baseWall.GetComponent<Collider>();
            collider.enabled = false;
            if (Application.isPlaying) Object.Destroy(collider); else Object.DestroyImmediate(collider);
            var top = Place(root, "Roof", center + Vector3.up * (walls.max.y - .67f), face);
            top.localScale = new Vector3((span + .33f) / 3.76f, .93f, (front + .32f) / 3.97f);
            float sign = lots % 2 == 0 ? 1 : -1;
            Vector3 wall = center + face * front;
            float floor = Mathf.Max(3.1f, walls.max.y - 3.2f);
            var backing = Place(root, "Siding", wall - face * .56f + Vector3.up * (floor - .18f), face);
            backing.localScale = new Vector3(span * .295f, 1, 7.2f);
            Vector3 bay = wall - side * (span * .31f * sign) + Vector3.up * floor;
            bool balcony = lots % 3 == 0 && span > 3.1f;
            float bayScale = Mathf.Min(1, span * .31f);
            var window = Place(root, balcony ? "Balcony" : "Window",
                bay + face * ((balcony ? .52f : .17f) * bayScale - .045f), face, bayScale);
            Spill(window, bay + face * .84f + Vector3.up * .45f, amber, 3.2f, 5.5f);
            bool shop = house.name.StartsWith("House_04") || house.name.StartsWith("House_08");
            if (!shop)
            {
                // Keep the existing front doors visible. Attach the timber fence only along a blank frontage.
                bool opening = System.Array.Exists(renderers, r => r.name.Contains("Door") &&
                    r.bounds.min.y < 2.2f && Vector3.Dot(r.bounds.center - center, face) > front - 1);
                if (!opening)
                {
                    Vector3 line = house.position + face * (depth / 2 - .15f);
                    float scale = Mathf.Min(1.26f,(width - .25f) / 7.7f);
                    Place(root,"Fence",line,face).localScale = new Vector3(scale,.88f,1);
                    Place(root,"Gate",line + side * (1.94f * scale),face).localScale = new Vector3(scale,.91f,1);
                    if (lots % 3 == 1) Place(root, "NoticeBoard", line - side * 1.52f + face * .14f,face);
                    Vector3 pane = wall + side * (span * .27f) + Vector3.up * (height + .73f);
                    var lower = Place(root, "Window", pane + face * .11f, face, .84f);
                    Spill(lower,pane + face * .8f + Vector3.up * .5f, amber, 4.4f, 5.5f);
                }
            }
            else
            {
                Spill(root, wall + face * 1.25f + Vector3.up * (height + 1.42f), amber, 6.2f, 7);
                Place(root, "NoticeBoard", wall + face * .38f - side * (span - .74f), face);
            }
            Garden(root, garden, face, width, depth, sign);
            if (SoraZoningRuntime.Placement(currentLotId) != null)
                drops[drops.Count - 1] = center + face * (front - .1f) + Vector3.up * Mathf.Min(walls.max.y - .35f, 4.63f);
            currentLotId = null;
        }

        void Garden(Transform root, Vector3 center, Vector3 face, float width, float depth, float sign)
        {
            Vector3 side = Vector3.Cross(Vector3.up, face) * sign;
            Vector3 front = center + face * (depth * .5f);
            Vector3 corner = front + side * (width * .5f - .38f);
            int seed = lots * 37;
            Place(root, lots % 3 == 1 ? "Pine" : "Broadleaf", corner - face * .42f,
                Quaternion.Euler(0, seed % 66 - 33, 0) * face, .84f + seed % 32 * .01f);
            Place(root, "Shrub", corner - face * .22f, face, .49f + seed % 21 * .01f);
            Place(root, lots % 2 == 0 ? "Planter" : "FlowerPot", corner - side * 1.15f + face * .12f, face);
            Place(root, "Pot", corner - side * 1.92f + face * .11f, face, .86f);
            if (Local && lots % 4 == 1)
                Place(root, "AC", corner - side * .7f - face * .67f, face, .84f);
            if (lots % 5 == 2)
                Place(root, "Bike", front - side * (width * .5f - 1.15f) + face * .12f, side);
            drops.Add(front - face * 2.36f + side * (width * .23f) + Vector3.up * 4.63f);
        }

        public void Finish(Transform city, Transform root)
        {
            var apron = Resources.Load<Material>("Alley/Pavers");
            var east = Resources.Load<Material>("Alley/East");
            var north = Resources.Load<Material>("Alley/North");
            if (lots != 75 || !apron || !east || !north) throw new System.InvalidOperationException("Incomplete alley kit");
            var roads = new GameObject("Paving and open drains").transform;
            roads.SetParent(root, false);
            var renderers = city.GetComponentsInChildren<MeshRenderer>();
            var streets = new List<Bounds>();
            foreach (var r in renderers)
            {
                if (r.name.StartsWith("V03/ROAD_PBR/") || r.name.StartsWith("V04/ASPHALT/"))
                {
                    r.sharedMaterial = r.bounds.size.x > r.bounds.size.z ? east : north;
                    streets.Add(r.bounds);
                }
            }
            float Surface(Vector3 at)
            {
                foreach (var b in streets)
                    if (at.x >= b.min.x && at.x <= b.max.x && at.z >= b.min.z && at.z <= b.max.z)
                        return b.max.y;
                return -.001f;
            }
            // The V05 vehicle wheels share a 2 cm datum, independent of the V03/V04 road elevations.
            foreach (var r in renderers)
            {
                if (r.name.StartsWith("V04/CROSSING/"))
                    r.transform.position += Vector3.up * (Surface(r.bounds.center) + .006f - r.bounds.max.y);
                else if (r.name.StartsWith("V05/KENNEY_CAR/"))
                    r.transform.position += Vector3.up * (Surface(r.bounds.center) - .02f);
            }
            var plan = SoraZoningRuntime.ActivePackage?.Streets;
            bool full = plan?.Segments.Count == 40;
            bool frontages = SoraCityFrontages.Available;
            foreach (var box in city.GetComponentsInChildren<BoxCollider>())
            {
                Vector3 p = box.bounds.center;
                if (box.name.StartsWith("VEHICLE - "))
                {
                    p.y = Surface(p) + .009f;
                    var shadow = Card(roads, shade, p);
                    shadow.localRotation = Quaternion.Euler(90,0,0);
                    shadow.localScale = new Vector3(box.size.x * 1.5f, box.size.z * 1.52f, 1);
                    SoraZoningTag.AttachVehicle(shadow.gameObject, box.name.Substring("VEHICLE - ".Length));
                }
                if (!box.name.StartsWith("ROAD_BLOCK - ")) continue;
                // Finish the sight line behind each of the 16 existing end barriers.
                Vector3 face = box.size.z > box.size.x ? Vector3.right * Mathf.Sign(-5.5f-p.x)
                    : Vector3.forward * Mathf.Sign(10.5f-p.z);
                Vector3 side = Vector3.Cross(Vector3.up, face);
                p.y = 0;
                Place(root, "Fence", p, face).localScale = new Vector3(1.1f,.91f,1);
                Place(root, "Gate", p + side * 2.13f, face);
                char endHouse = p.x + p.z > 0 ? 'B' : 'D';
                if (frontages)
                {
                    // RoadCenters uses author coordinates, mirrored along X in Unity.
                    string row = face.x > 0 ? "CADB" : face.x < 0 ? "BDCA" : face.z > 0 ? "CBAD" : "DBCA";
                    float road = face.x != 0 ? p.z - city.position.z : city.position.x - p.x;
                    int index = System.Array.IndexOf(SoraCityStreetProps.RoadCenters, Mathf.Round(road));
                    if (index >= 0 && index < row.Length) endHouse = row[index];
                }
                Place(root, "House" + endHouse, p - face * 7.8f, face, 1.12f);
                Place(root, "Pine", p - side * 6 - face * 2, face, 1.33f);
                Place(root, "Broadleaf", p + side * 5 - face * 2, face, 1.21f);
            }
            // Fill the exposed gap between the safety floor and the houses, leaving the shop untouched.
            float[] edges = { -63, -49.5f, -40.5f, -4.5f, 4.5f, 40.5f, 49.5f, 85.5f, 94.5f, 108 };
            for (int x = 0; x < edges.Length; x += 2)
            for (int z = 0; z < edges.Length; z += 2)
            {
                float left = 17 - edges[x + 1], right = 17 - edges[x];
                float back = edges[z] - 12, front = edges[z + 1] - 12;
                if (x == 4 && z == 4)
                {
                    Pave(left, -7.2f, back, front);
                    Pave(7.2f, right, back, front);
                    Pave(-7.2f, 7.2f, 5.65f, front);
                }
                else Pave(left, right, back, front);

                void Pave(float x0, float x1, float z0, float z1)
                {
                    var tile = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    tile.name = "BLOCK_LAND/Alley";
                    tile.transform.SetParent(roads, false);
                    tile.transform.position = new Vector3((x0 + x1) / 2, -.121f, (z0 + z1) / 2);
                    tile.transform.localScale = new Vector3(x1 - x0, .24f, z1 - z0);
                    tile.GetComponent<MeshRenderer>().sharedMaterial = apron;
                }
            }

            if (full)
            {
                foreach (var r in renderers)
                    if (r.name.StartsWith("V04/CROSSING/")) r.enabled = false;
                foreach (var segment in plan.Segments)
                foreach (var post in segment.Items)
                {
                    if (post.Type != "pole") continue;
                    var at = new Vector3(post.X, post.Y, post.Z);
                    Vector3 inward = post.Side switch
                    {
                        "E" => Vector3.left, "W" => Vector3.right, "N" => Vector3.back, _ => Vector3.forward
                    };
                    var axis = Vector3.Cross(Vector3.up, inward);
                    var pole = Place(root, "Pole", at, axis);
                    pole.localScale = new Vector3(1, (post.Dy - .12f) / 6.841f, 1);
                    poles.Add(pole.TransformPoint(0, 6.841f, 0));
                    if (poles.Count % 3 != 0)
                    {
                        var arm = Place(root, "Streetlight", at, inward);
                        Card(arm, halo, new Vector3(0,4.23f,1.08f)).localScale = Vector3.one * 2.1f;
                        Spill(arm, arm.TransformPoint(0,4.02f,1.08f), new Color(1,.65f,.31f),19,11);
                    }
                    if (poles.Count % 3 == 1) Place(root, "Mirror", at + Vector3.up * 2.15f + inward * .42f, inward + axis);
                }
            }
            else foreach (float c in SoraCityStreetProps.RoadCenters)
            {
                Corridor(root, roads, new Vector3(17 - c, 0, -12), Vector3.forward, Surface);
                Corridor(root, roads, new Vector3(17, 0, -12 + c), Vector3.left, Surface);
            }
            foreach (var end in drops)
            {
                if (poles.Count == 0) break;
                Vector3 nearest = poles[0];
                foreach (var p in poles)
                    if ((p - end).sqrMagnitude < (nearest - end).sqrMagnitude) nearest = p;
                if ((nearest - end).sqrMagnitude > 19 * 19) continue;
                Vector3 delta = end - nearest;
                delta.y = 0;
                Place(root, "ServiceDrop", nearest, delta).localScale = new Vector3(1, (nearest.y - end.y) / 1.372f, delta.magnitude / 5);
            }
            // Same curb spaces and collision envelopes as the original three minivans.
            Car(root, new Vector3(8.5f, -.053f, -9.2f), Vector3.left);
            Car(root, new Vector3(-16.5f, -.053f, -14.8f), Vector3.right);
            Car(root, new Vector3(31.5f, -.053f, -9.2f), Vector3.left);
            if (Application.isPlaying)
                root.gameObject.AddComponent<SoraDistrictLightCuller>().Initialize(root);
            Physics.SyncTransforms();
            Debug.Log($"SORA ALLEY: {lots} lots, {poles.Count} poles, local storefronts={Local}.");
        }

        void Car(Transform root, Vector3 at, Vector3 direction)
        {
            var car = Place(root, "Car", at, direction);
            SoraZoningTag.AttachVehicle(car.gameObject, SoraZoningMath.ResolveMinivanId(at.x, at.z));
            var shadow = Card(car, shade, Vector3.up * .006f);
            shadow.localRotation = Quaternion.Euler(90, 0, 0);
            shadow.localScale = new Vector3(2.56f, 5.12f, 1);
            var box = car.gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(1.95f, 1.85f, 3.6f);
            box.center = new Vector3(0, .978f, 0);
            foreach (float x in new[] { -.548f, .548f })
            {
                Card(car, beamHalo, new Vector3(x, .713f, 1.767f));
                var beam = Spill(car, car.TransformPoint(x, .713f, 1.74f), new Color(1, .91f, .7f), 22, 14);
                beam.transform.localRotation = Quaternion.Euler(9, 0, 0);
                beam.type = LightType.Spot;
                beam.spotAngle = 68;
                beam.innerSpotAngle = 26;
            }
        }

        void Corridor(Transform root, Transform roads, Vector3 origin, Vector3 axis, System.Func<Vector3, float> surface)
        {
            var street = SoraZoningRuntime.ActivePackage?.Streets?.Segments.Find(s => s.Id == "H2-2");
            bool h2 = street != null && street.Items.Exists(i => i.Type == "pole" && i.Origin != null) && origin.z == -12 && axis == Vector3.left;
            Vector3 side = Vector3.Cross(Vector3.up, axis);
            foreach (int sign in new[] { -1, 1 })
            {
                Vector3 inward = -side * sign;
                Vector3 previous = default;
                bool wasPost = false;
                for (int i = 0; i < 8; i++)
                {
                    float t = -56.25f + 22.5f * i;
                    Vector3 at = origin + axis * t - inward * 4.18f;
                    if (at.z > -17 && at.z < -7 && Mathf.Abs(at.x) < 8) at.x = 9.45f;
                    at.y = surface(at) + .009f;
                    Vector3 forward = axis * sign;
                    float height = sign > 0 ? 1 : .814f;
                    var post = h2 ? street.Items.Find(s => s.Type == "pole" && s.Origin != null &&
                        Mathf.Abs(s.Origin.X - at.x) < .01f && Mathf.Abs(s.Origin.Z - at.z) < .01f) : null;
                    if (post != null)
                    {
                        at = new Vector3(post.X, post.Y, post.Z);
                        height = (7.2f - at.y) / 6.841f;
                    }
                    else
                    {
                        var pole = Place(root, "Pole", at, forward);
                        pole.localScale = new Vector3(1,height,1);
                    }
                    poles.Add(at + Vector3.up * (6.841f * height));
                    if (i != 0 && (post != null || wasPost))
                    {
                        // The north run ends on either side of MART. Only span the five PHO segments.
                        var wire = street.Items.Find(w => w.Type == "wire" && w.X > at.x && w.X < previous.x &&
                            Mathf.Abs(w.Z - at.z) < .25f);
                        if (wire != null)
                        {
                            var start = poles[poles.Count - 1];
                            var end = poles[poles.Count - 2];
                            var cable = new GameObject(wire.Id).AddComponent<LineRenderer>();
                            cable.transform.SetParent(root, false);
                            cable.sharedMaterial = block;
                            cable.generateLightingData = true;
                            cable.widthMultiplier = wire.Dz;
                            cable.positionCount = 25;
                            for (int j = 0; j < cable.positionCount; j++)
                            {
                                float fraction = j / 24f;
                                cable.SetPosition(j, Vector3.Lerp(start, end, fraction) - Vector3.up * (4 * .42f * fraction * (1 - fraction)));
                            }
                        }
                    }
                    else if (i != 0)
                    {
                        Vector3 mid = (previous + at) * .5f + forward * .093f;
                        Place(root, "WireSpan", mid, forward).localScale = new Vector3(1, height, Vector3.Distance(previous, at) / 18);
                    }
                    wasPost = post != null;
                    previous = at;
                    if ((i + sign + 1) % 3 != 0)
                    {
                        var arm = Place(root, "Streetlight", at, inward);
                        Card(arm, halo, new Vector3(0, 4.23f, 1.08f)).localScale = Vector3.one * 2.1f;
                        Spill(arm, arm.TransformPoint(0, 4.02f, 1.08f), new Color(1, .65f, .31f), 19, 11);
                    }
                    if (i % 3 == 1) Place(root, "Mirror", at + Vector3.up * 2.15f + inward * .42f, (inward + axis).normalized);
                }
                for (int block = -1; block <= 1; block++)
                {
                    Vector3 middle = origin + axis * (45 * block + 22.5f);
                    if (h2 && block == 0) continue;
                    float y = surface(middle);
                    for (int n = 0; n < 6; n++)
                    {
                        Vector3 p = middle + axis * (6 * n - 15) - inward * 4.33f;
                        if (p.z > -8 && p.z < -7 && Mathf.Abs(p.x) < 10) continue;
                        p.y = y + .012f;
                        Place(roads, "DrainRun", p, sign * axis);
                    }
                    Place(roads, "Manhole", middle - inward * 2.85f + axis * sign * 8 + Vector3.up * (y + .007f), axis);
                }
            }
        }

        internal static void BatchStaticDistrict(Transform city)
        {
            if (city == null) return;
            var excluded = new HashSet<Transform>();
            void ExcludeSubtree(Transform root)
            {
                if (!root || !excluded.Add(root)) return;
                for (int i = 0; i < root.childCount; i++) ExcludeSubtree(root.GetChild(i));
            }
            foreach (var tag in city.GetComponentsInChildren<SoraZoningTag>(true))
                if (tag != null && !string.IsNullOrEmpty(tag.VehicleId))
                    ExcludeSubtree(tag.transform);
            foreach (var t in city.GetComponentsInChildren<Transform>(true))
            {
                if (!t) continue;
                if (t.name == "Car" || t.name == "Japan_Minivan_Inst" || t.name.StartsWith("V05/KENNEY_CAR/", System.StringComparison.Ordinal))
                    ExcludeSubtree(t);
                else if (t.name == "Broadleaf" && Vector3.Distance(t.position, new Vector3(-7.18f, 0f, -49.83f)) < 1.0f)
                    ExcludeSubtree(t);
                else if (t.GetComponent<LODGroup>() != null)
                    ExcludeSubtree(t);
            }
            var marker = city.GetComponent<SoraZoningAppliedMarker>();
            if (marker != null)
                foreach (var up in marker.PendingGlbUpgrades)
                    if (up?.FallbackObject != null) ExcludeSubtree(up.FallbackObject.transform);

            var scanRoots = new List<Transform>();
            var ntrRoot = city.Find(SoraNtrRuntimeDistrict.RootName);
            if (ntrRoot != null) scanRoots.Add(ntrRoot);
            var alleyRoot = city.Find(RootName);
            if (alleyRoot != null) scanRoots.Add(alleyRoot);
            var overlayVisuals = city.Find(SoraZoningRuntime.OverlayRootName + "/" + SoraZoningRuntime.VisualsName);
            if (overlayVisuals != null) scanRoots.Add(overlayVisuals);
            for (int i = 0; i < city.childCount; i++)
            {
                var c = city.GetChild(i);
                if (c.name.StartsWith("V03 ", System.StringComparison.Ordinal) || c.name.StartsWith("V05 ", System.StringComparison.Ordinal))
                    scanRoots.Add(c);
            }

            var buckets = new Dictionary<(int cx, int cz, int layer, bool shadow), List<GameObject>>();
            foreach (var scanRoot in scanRoots)
            {
                foreach (var r in scanRoot.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!r || !r.enabled || !r.gameObject.activeInHierarchy || excluded.Contains(r.transform)) continue;
                    if (r.name is "LightHalo" or "HeadlightHalo" or "CarShadow") continue;
                    if (r.GetComponentInParent<LODGroup>() != null) continue;
                    var mf = r.GetComponent<MeshFilter>();
                    if (!mf || !mf.sharedMesh || !mf.sharedMesh.isReadable) continue;
                    var mats = r.sharedMaterials;
                    if (mats == null || mats.Length == 0) continue;
                    bool batchable = true;
                    for (int m = 0; m < mats.Length; m++)
                    {
                        var mat = mats[m];
                        if (!mat || mat.renderQueue >= 2450 || mat.shader == null || mat.shader.name == "SORA/Alley Glow")
                        {
                            batchable = false;
                            break;
                        }
                    }
                    if (!batchable) continue;
                    Vector3 s = r.transform.lossyScale;
                    if (s.x * s.y * s.z <= 0f) continue;
                    Vector3 pos = r.transform.position;
                    var key = (Mathf.FloorToInt(pos.x / 45f), Mathf.FloorToInt(pos.z / 45f), r.gameObject.layer,
                        r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off);
                    if (!buckets.TryGetValue(key, out var list)) buckets[key] = list = new List<GameObject>();
                    list.Add(r.gameObject);
                }
            }

            var batchHost = new GameObject("SORA Static Batch Host");
            batchHost.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            batchHost.transform.localScale = Vector3.one;
            batchHost.transform.SetParent(city, true);

            int batchedCount = 0;
            int bucketCount = 0;
            foreach (var list in buckets.Values)
            {
                if (list.Count < 2) continue;
                StaticBatchingUtility.Combine(list.ToArray(), batchHost);
                batchedCount += list.Count;
                bucketCount++;
            }
            Debug.Log($"SORA STATIC BATCH: batched {batchedCount} renderers across {bucketCount} spatial cells.");
        }
    }

    internal sealed class SoraDistrictLightCuller : MonoBehaviour
    {
        private readonly List<Light> lights = new();
        private Vector3 lastEye = Vector3.positiveInfinity;
        private Camera lastCam;
        private int lastOverheadMode = -1;
        private readonly float[] cullDistances = new float[32];

        public void Initialize(Transform root)
        {
            lights.Clear();
            foreach (var l in root.GetComponentsInChildren<Light>(true))
            {
                if (!l || l.type != LightType.Point) continue;
                var tag = l.GetComponentInParent<SoraZoningTag>();
                if (tag != null && !string.IsNullOrEmpty(tag.VehicleId)) continue;
                lights.Add(l);
            }
            lastEye = Vector3.positiveInfinity;
            lastOverheadMode = -1;
        }

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (!cam) return;
            Vector3 eye = cam.transform.position;
            bool overhead = eye.y > 30f;
            int overheadMode = overhead ? 1 : 0;
            if (cam != lastCam || overheadMode != lastOverheadMode)
            {
                lastCam = cam;
                lastOverheadMode = overheadMode;
                cullDistances[SoraRainReflection.DetailVisualLayer] = overhead ? 0f : 46f;
                cam.layerCullDistances = cullDistances;
                cam.layerCullSpherical = true;
            }
            if ((lastEye - eye).sqrMagnitude < 4f) return;
            lastEye = eye;
            for (int i = 0; i < lights.Count; i++)
            {
                Light l = lights[i];
                if (!l) continue;
                if (overhead)
                {
                    if (!l.enabled) l.enabled = true;
                    continue;
                }
                Vector3 p = l.transform.position;
                float dx = p.x - eye.x;
                float dz = p.z - eye.z;
                float limit = l.enabled ? 54f : 48f;
                bool active = dx * dx + dz * dz < limit * limit;
                if (active != l.enabled) l.enabled = active;
            }
        }
    }
}
