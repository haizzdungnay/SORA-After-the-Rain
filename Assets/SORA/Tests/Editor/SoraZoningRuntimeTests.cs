using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Sora.AfterTheRain.Demo.Tests
{
    /// <summary>
    /// EditMode regression tests for the opt-in SORA zoning loader/applier (NAP).
    /// Must be executed in Unity 6000.3.7f1 Test Runner (./Tools/Test-SORA.ps1).
    /// </summary>
    public sealed class SoraZoningRuntimeTests
    {
        private const string ValidPilotBundle = @"{
  ""schema"": 1,
  ""id"": ""NAP"",
  ""layouts"": [
    {
      ""id"": ""B05"",
      ""lots"": [
        {""id"":""B05-B"",""x"":-7.275,""z"":12.425,""dx"":6.85,""dz"":7.85,""face"":""S"",""door"":[-7.275,8.5],""model"":""B05-B""},
        {""id"":""NE-01"",""x"":0,""z"":0,""dx"":14,""dz"":11,""face"":""S"",""door"":[0,-5.25],""model"":""SORA MART""},
        {""id"":""NE-03"",""x"":7,""z"":15,""dx"":7,""dz"":10,""face"":""E"",""door"":[9.54,15.42],""model"":""House_08""}
      ],
      ""lanes"": [
        {""id"":""B05-1"",""width"":2.05,""points"":[[-23.5,4.65],[-8.7,4.65],[-8.7,7.05],[12.5,7.05]]}
      ],
      ""props"": [
        {""id"":""P021"",""action"":""move"",""x"":-11.15,""z"":9.55,""yaw"":-90,""dx"":0.78,""dz"":1.5}
      ],
      ""extraProps"": [
        {""id"":""B05-X01"",""action"":""add"",""model"":""Bike"",""x"":-2.55,""z"":10.08,""yaw"":180,""dx"":0.57,""dz"":1.79,""collision"":""none""}
      ],
      ""yards"": [
        {""id"":""B05-BIKE"",""x"":-1.25,""z"":10.1,""dx"":3.7,""dz"":3,""use"":""Bike yard""}
      ]
    },
    {
      ""id"": ""B04"",
      ""lots"": [
        {""id"":""B04-A"",""x"":-10.225,""z"":-34.0,""dx"":6.05,""dz"":7.0,""face"":""S"",""door"":[-10.225,-37.5],""model"":""B04-A""},
        {""id"":""SE-01"",""x"":-0.4,""z"":-22.75,""dx"":9.6,""dz"":8.0,""face"":""N"",""door"":[-0.4,-18.75],""model"":""House_04""}
      ],
      ""lanes"": [
        {""id"":""B04-1"",""width"":2.2,""points"":[[-7.0,-16.5],[-7.0,-28.8],[-5.35,-28.8],[-5.35,-52.5]]}
      ],
      ""props"": [
        {""id"":""P014"",""action"":""remove"",""x"":-7.8,""z"":-33.04,""yaw"":90,""dx"":0.78,""dz"":1.5}
      ],
      ""yards"": [
        {""id"":""B04-WEST"",""x"":-18.5,""z"":-34.5,""dx"":4.0,""dz"":6.0,""use"":""Pocket yard""}
      ]
    }
  ],
  ""models"": [
    {""id"":""B05-B"",""source"":""Alley/Prefabs/HouseB"",""size"":[6.85,6.2,7.85],""front"":""+Z"",""groundY"":0,""door"":[0,0,3.925],""parts"":[],""rights"":""project-original""},
    {""id"":""B04-A"",""source"":""MissingFolder/DoesNotExist"",""size"":[6.05,6.4,7.0],""front"":""+Z"",""groundY"":0,""door"":[0,0,3.5],""parts"":[],""rights"":""unverified""}
  ],
  ""anchors"": [
    {
      ""id"":""SE-01"",""model"":""House_04"",""baseY"":1.90,""door"":[0,1.90,3.6],""front"":""+Z"",""yawFix"":0,
      ""boxes"":[
        {""name"":""Wall"",""center"":[0,3.0,0],""size"":[8.8,6.0,7.2],""cover"":false},
        {""name"":""Eave"",""center"":[0,3.4,4.0],""size"":[8.8,0.2,1.2],""cover"":true}
      ],
      ""decision"":""adjust"",""evidence"":""sample""
    },
    {
      ""id"":""NE-03"",""model"":""House_08"",""baseY"":0.18,""door"":[0,0.18,-3.5],""front"":""-Z"",""yawFix"":0,
      ""boxes"":[
        {""name"":""Wall"",""center"":[0,3.0,0],""size"":[6.2,6.0,8.5],""cover"":false}
      ],
      ""decision"":""adjust"",""evidence"":""sample""
    }
  ],
  ""vehicles"": {
    ""old"": [
      {""id"":""B06-PARK-0"",""model"":""XE-02"",""action"":""move"",""parts"":[""renderer"",""shadow"",""collider""]},
      {""id"":""EDGE_WEST_0"",""model"":""van"",""action"":""remove"",""parts"":[""renderer"",""shadow"",""collider""]},
      {""id"":""Car--16.5"",""model"":""XE-01"",""action"":""move"",""parts"":[""renderer"",""shadow"",""light"",""halo"",""collider""]},
      {""id"":""Car-8.5"",""model"":""Car"",""action"":""optionalVan"",""parts"":[""renderer"",""shadow"",""light"",""halo"",""collider""]},
      {""id"":""Car-31.5"",""model"":""Car"",""action"":""optionalVan"",""parts"":[""renderer"",""shadow"",""light"",""halo"",""collider""]}
    ],
    ""parking"": [
      {""id"":""PARK-B05-01"",""model"":""XE-02"",""x"":9.55,""y"":0,""z"":1.1,""yaw"":0,""dx"":2.1,""dy"":1.85,""dz"":4.4}
    ]
  },
  ""streets"": {
    ""segments"": [
      {""id"":""H2-2"",""width"":9,""walkLeft"":1.7,""walkRight"":1.7,""items"":[
        {""id"":""ST-H2-2-01"",""type"":""sidewalk"",""x"":-5.5,""y"":-0.05,""z"":-16.5,""yaw"":0,""dx"":36,""dy"":0.1,""dz"":1.7,""source"":"""",""material"":""Alley/Pavers"",""collision"":""solid""}
      ]}
    ],
    ""nodes"": [
      {""id"":""V3-H2"",""x"":17,""z"":-12,""items"":[]}
    ]
  },
  ""rim"": {
    ""sides"": [
      {""id"":""H4-2-N"",""items"":[]}
    ],
    ""ends"": [
      {""id"":""ROAD_END_NORTH_0"",""items"":[]}
    ],
    ""corners"": [
      {""id"":""NW"",""items"":[]}
    ]
  }
}";

        [TearDown]
        public void TearDown()
        {
            SoraZoningRuntime.ResetActiveConfiguration();
        }

        [Test]
        public void ValidSampleBundlePassesSchemaAndContractValidation()
        {
            SoraZoningPackage pkg;
            SoraZoningValidationResult val;
            bool ok = SoraZoningLoader.LoadBundleJson(ValidPilotBundle, out pkg, out val);
            Assert.That(ok, Is.True, string.Join("; ", val.Errors));
            Assert.That(pkg.Schema, Is.EqualTo(1));
            Assert.That(pkg.Id, Is.EqualTo("NAP"));
            Assert.That(pkg.Layouts.Count, Is.EqualTo(2));
            Assert.That(pkg.Models.Count, Is.EqualTo(2));
            Assert.That(pkg.Anchors.Count, Is.EqualTo(2));
            Assert.That(pkg.Vehicles.Old.Count, Is.EqualTo(5));
            Assert.That(pkg.Vehicles.Parking.Count, Is.EqualTo(1));
            Assert.That(pkg.Streets.Segments.Count, Is.EqualTo(1));
            Assert.That(pkg.Streets.Nodes.Count, Is.EqualTo(1));
            Assert.That(pkg.Rim.Sides.Count, Is.EqualTo(1));
        }

        [Test]
        public void LoaderRejectsInvalidIdsDuplicateIdsBadSchemaAndUnsafePaths()
        {
            string[] invalidPayloads =
            {
                @"{""schema"":2,""id"":""NAP"",""layouts"":[]}",
                @"{""schema"":1,""id"":""B05"",""lots"":[{""id"":""BAD-99"",""x"":0,""z"":0,""dx"":5,""dz"":5,""face"":""N"",""door"":[0,2],""model"":""House_01""}]}",
                @"{""schema"":1,""id"":""B05"",""lots"":[{""id"":""NE-02"",""x"":-15,""z"":-1,""dx"":8,""dz"":8,""face"":""S"",""door"":[-15,-5],""model"":""House_01""},{""id"":""NE-02"",""x"":-15,""z"":-1,""dx"":8,""dz"":8,""face"":""S"",""door"":[-15,-5],""model"":""House_01""}]}",
                @"{""schema"":1,""id"":""B05"",""extraProps"":[{""id"":""P021"",""action"":""add"",""model"":""Bike"",""x"":-2,""z"":10,""yaw"":0,""dx"":1,""dz"":1}]}",
                @"{""schema"":1,""id"":""N05"",""models"":[{""id"":""B05-A"",""source"":""../outside/evil.glb"",""size"":[4,6,8],""front"":""+Z"",""groundY"":0,""door"":[0,0,4],""parts"":[],""rights"":""unverified""}]}",
                @"{""schema"":1,""id"":""B05"",""props"":[{""id"":""P021"",""action"":""move"",""x"":0,""z"":-6.5,""yaw"":0,""dx"":1,""dz"":1}]}",
                @"{""schema"":1,""id"":""B05"",""props"":[{""id"":""P021"",""action"":""move"",""x"":""NaN"",""z"":10,""yaw"":0,""dx"":1,""dz"":1}]}"
            };

            foreach (string payload in invalidPayloads)
            {
                SoraZoningPackage pkg;
                SoraZoningValidationResult val;
                bool ok = SoraZoningLoader.LoadBundleJson(payload, out pkg, out val);
                Assert.That(ok, Is.False, "Expected rejection for: " + payload);
                Assert.That(val.Errors, Is.Not.Empty);
            }
        }

        [Test]
        public void AnchorElevationFormulaAndHouse08SingleFlipAreDeterministic()
        {
            Assert.That(SoraZoningMath.ComputeAnchoredWorldY(0f, 1.90f, 0.85f), Is.EqualTo(-1.615f).Within(0.001f));
            Assert.That(SoraZoningMath.ComputeAnchoredWorldY(0f, 1.90f, 1.00f), Is.EqualTo(-1.90f).Within(0.001f));

            // House_08 local front is -Z; facing East (+X) must rotate to 270 deg (-90), not double-flip to 90 deg.
            float yaw = SoraZoningMath.ComputeWorldYaw("E", "-Z", 0f);
            Assert.That(yaw, Is.EqualTo(270f).Within(0.001f));
            Vector3 rotatedFront = Quaternion.Euler(0f, yaw, 0f) * Vector3.back;
            Assert.That(Vector3.Dot(rotatedFront.normalized, Vector3.right), Is.GreaterThan(0.999f));
        }

        [Test]
        public void SelectivePilotAppliesOnceSeparatesCoversChecksOccupancyAndTogglesH2Vans()
        {
            bool prevOverride = SoraNtrRuntimeDistrict.AllowLocalOverride;
            var ownerObj = new GameObject("Zoning test owner");
            var worldObj = new GameObject("Zoning test world");
            try
            {
                SoraNtrRuntimeDistrict.AllowLocalOverride = false;
                var owner = ownerObj.AddComponent<SoraDemoCore>();

                // Place a twin inside B04-A to ensure solid collider is skipped safely.
                var twinGo = new GameObject("Test Twin");
                twinGo.transform.position = new Vector3(-10.225f, 0f, -34.0f);
                owner.Characters.Add(twinGo.AddComponent<SoraDemoCharacter>());

                SoraZoningPackage pkg;
                SoraZoningValidationResult val;
                Assert.That(SoraZoningLoader.LoadBundleJson(ValidPilotBundle, out pkg, out val), Is.True);

                var opts = new SoraZoningLoadOptions
                {
                    BlockFilter = new HashSet<string> { "B04", "B05" },
                    IncludeOptionalH2Vans = false
                };
                SoraZoningRuntime.Configure(pkg, opts);

                Assert.That(SoraCityRuntimeWorld.TryBuild(worldObj.transform, owner), Is.True);
                Transform city = worldObj.transform.Find("SORA_CITY_V05_REAL_ASSETS - 9 blocks - 42 Kenney vehicles");
                Assert.That(city, Is.Not.Null);

                Transform overlay = city.Find(SoraZoningRuntime.OverlayRootName);
                Assert.That(overlay, Is.Not.Null);
                Assert.That(overlay.position, Is.EqualTo(Vector3.zero), "Overlay must sit at Unity world origin (no double offset).");

                var marker = city.GetComponent<SoraZoningAppliedMarker>();
                Assert.That(marker, Is.Not.Null);
                Assert.That(SoraZoningRuntime.LastReport.Applied, Is.True);
                Assert.That(SoraZoningRuntime.LastReport.FallbackModelsUsed, Is.GreaterThanOrEqualTo(1));
                Assert.That(SoraZoningRuntime.LastReport.SkippedOccupiedIds, Contains.Item("B04-A"));

                // Prevent double application.
                SoraZoningApplyReport second;
                Assert.That(SoraZoningRuntime.TryApply(worldObj.transform, city, owner, pkg, opts, out second), Is.False);
                Assert.That(second.AlreadyApplied, Is.True);

                // Visuals carry zero colliders; RainCovers stay on layer 6 and exclude actors.
                Assert.That(overlay.Find(SoraZoningRuntime.VisualsName).GetComponentsInChildren<Collider>(true), Is.Empty);
                var covers = overlay.Find(SoraZoningRuntime.RainCoversName).GetComponentsInChildren<BoxCollider>(true);
                Assert.That(covers.Length, Is.GreaterThanOrEqualTo(1));
                foreach (var c in covers)
                {
                    Assert.That(c.gameObject.layer, Is.EqualTo(6), "Rain cover must stay on TagManager layer 6 (RainCoverLayer).");
                    Assert.That((c.excludeLayers.value & 1) != 0, Is.True);
                }

                // 122-box manifest hierarchy stays intact; withdrawn vehicles are disabled synchronously.
                Transform collisions = city.Cast<Transform>()
                    .First(t => t.name == "REAL CITY COLLISIONS - 60 buildings / 42 cars / 4 walls / 16 ends");
                Assert.That(collisions.Cast<Transform>().Count(t => t.name != "Continuous safety floor under 171m map"), Is.EqualTo(122));
                var b06Col = collisions.Find("VEHICLE - B06-PARK-0").GetComponent<BoxCollider>();
                Assert.That(b06Col.enabled, Is.False);
                bool b06AnyRendererOn = city.GetComponentsInChildren<MeshRenderer>(true)
                    .Any(r => r.name.StartsWith("V05/KENNEY_CAR/B06-PARK-0/") && r.enabled);
                Assert.That(b06AnyRendererOn, Is.False);

                // Optional H2 vans default off and toggle independently.
                bool van85, van315;
                Assert.That(marker.TryGetOptionalVanState("Car-8.5", out van85) && !van85, Is.True);
                Assert.That(marker.TryGetOptionalVanState("Car-31.5", out van315) && !van315, Is.True);
                Assert.That(marker.SetOptionalVanEnabled("Car-8.5", true), Is.True);
                Assert.That(marker.TryGetOptionalVanState("Car-8.5", out van85) && van85, Is.True);
                Assert.That(marker.TryGetOptionalVanState("Car-31.5", out van315) && !van315, Is.True);
            }
            finally
            {
                SoraNtrRuntimeDistrict.AllowLocalOverride = prevOverride;
                Object.DestroyImmediate(worldObj);
                Object.DestroyImmediate(ownerObj);
            }
        }

        [Test]
        public void LegacyModeStaysUnchangedWhenZoningNotConfigured()
        {
            bool prevOverride = SoraNtrRuntimeDistrict.AllowLocalOverride;
            var ownerObj = new GameObject("Legacy test owner");
            var worldObj = new GameObject("Legacy test world");
            try
            {
                SoraNtrRuntimeDistrict.AllowLocalOverride = false;
                SoraZoningRuntime.ResetActiveConfiguration();
                var owner = ownerObj.AddComponent<SoraDemoCore>();
                Assert.That(SoraCityRuntimeWorld.TryBuild(worldObj.transform, owner), Is.True);

                Transform city = worldObj.transform.Find("SORA_CITY_V05_REAL_ASSETS - 9 blocks - 42 Kenney vehicles");
                Assert.That(city, Is.Not.Null);
                Assert.That(city.Find(SoraZoningRuntime.OverlayRootName), Is.Null);
                Assert.That(city.GetComponent<SoraZoningAppliedMarker>(), Is.Null);

                Transform portable = city.Find("SORA Three.js District");
                Assert.That(portable, Is.Not.Null);
                Assert.That(portable.Cast<Transform>().Count(t => t.name.Contains("_Lot_")), Is.EqualTo(75));
                Assert.That(portable.Cast<Transform>().Count(t => t.name == "Car"), Is.EqualTo(3));
            }
            finally
            {
                SoraNtrRuntimeDistrict.AllowLocalOverride = prevOverride;
                Object.DestroyImmediate(worldObj);
                Object.DestroyImmediate(ownerObj);
            }
        }

        [Test]
        public void DistrictClearancesAndObstacleCollidersApplySafely()
        {
            var ownerObj = new GameObject("Clearance test owner");
            var worldObj = new GameObject("Clearance test world");
            try
            {
                var owner = ownerObj.AddComponent<SoraDemoCore>();
                var cityObj = new GameObject("SORA_CITY_TEST");
                cityObj.transform.SetParent(worldObj.transform, false);
                var districtObj = new GameObject(SoraNtrRuntimeDistrict.RootName);
                districtObj.transform.SetParent(cityObj.transform, false);

                GameObject Spawn(string name, Vector3 pos, float yaw, float scale)
                {
                    var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    go.name = name;
                    go.transform.SetParent(districtObj.transform, false);
                    go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
                    go.transform.localScale = Vector3.one * scale;
                    Object.DestroyImmediate(go.GetComponent<Collider>());
                    return go;
                }

                var dumpster = Spawn("Dumpster_Inst", new Vector3(-11.45f, 0f, 11.35f), 180f, 1f);
                var boardB08 = Spawn("NoticeBoard", new Vector3(-61.55f, 0f, 28.08f), 0f, 1f);
                var boardB06 = Spawn("NoticeBoard", new Vector3(-23.08f, 0f, 51.24f), 270f, 1f);
                var boardB09 = Spawn("NoticeBoard", new Vector3(-62.68f, 0f, 38.00f), 180f, 1f);
                var pineB08 = Spawn("Pine", new Vector3(-67.98f, 0f, 9.595f), -90f, 0.88f);
                var shrubB08a = Spawn("Shrub", new Vector3(-68.18f, 0f, 9.595f), -90f, 0.62f);
                var broadleafB08 = Spawn("Broadleaf", new Vector3(-67.98f, 0f, 11.405f), -90f, 0.93f);
                var shrubB08b = Spawn("Shrub", new Vector3(-68.18f, 0f, 11.405f), -90f, 0.57f);
                var broadleafB09 = Spawn("Broadleaf", new Vector3(-67.98f, 0f, 56.405f), -90f, 0.89f);
                var shrubB09 = Spawn("Shrub", new Vector3(-68.18f, 0f, 56.405f), -90f, 0.60f);

                const string json = @"{
  ""schema"": 1,
  ""id"": ""CLR"",
  ""layouts"": [
    {""id"": ""B05"", ""lots"": [], ""lanes"": [], ""props"": [], ""extraProps"": [], ""yards"": []},
    {""id"": ""B06"", ""lots"": [], ""lanes"": [], ""props"": [], ""extraProps"": [], ""yards"": []},
    {""id"": ""B08"", ""lots"": [], ""lanes"": [], ""props"": [], ""extraProps"": [], ""yards"": []},
    {""id"": ""B09"", ""lots"": [], ""lanes"": [], ""props"": [], ""extraProps"": [], ""yards"": []}
  ]
}";
                SoraZoningPackage pkg;
                SoraZoningValidationResult val;
                Assert.That(SoraZoningLoader.LoadBundleJson(json, out pkg, out val), Is.True, string.Join("; ", val.Errors));

                SoraZoningApplyReport report;
                Assert.That(SoraZoningRuntime.TryApply(worldObj.transform, cityObj.transform, owner, pkg, new SoraZoningLoadOptions(), out report), Is.True);

                // Relocations & canopy scaling
                Assert.That(Vector3.Distance(boardB08.transform.position, new Vector3(-58.45f, 0f, 27.55f)), Is.LessThan(0.01f));
                Assert.That(Vector3.Distance(boardB06.transform.position, new Vector3(-22.85f, 0f, 47.05f)), Is.LessThan(0.01f));
                Assert.That(Vector3.Distance(boardB09.transform.position, new Vector3(-65.80f, 0f, 38.45f)), Is.LessThan(0.01f));

                Assert.That(Vector3.Distance(pineB08.transform.position, new Vector3(-67.65f, 0f, 9.85f)), Is.LessThan(0.01f));
                Assert.That(pineB08.transform.localScale.x, Is.LessThanOrEqualTo(0.35f));
                Assert.That(shrubB08a.transform.localScale.x, Is.LessThanOrEqualTo(0.35f));
                Assert.That(Vector3.Distance(broadleafB08.transform.position, new Vector3(-67.65f, 0f, 11.20f)), Is.LessThan(0.01f));
                Assert.That(broadleafB08.transform.localScale.x, Is.LessThanOrEqualTo(0.35f));
                Assert.That(shrubB08b.transform.localScale.x, Is.LessThanOrEqualTo(0.35f));

                Assert.That(Vector3.Distance(broadleafB09.transform.position, new Vector3(-67.85f, 0f, 62.35f)), Is.LessThan(0.01f));
                Assert.That(broadleafB09.transform.localScale.x, Is.LessThanOrEqualTo(0.35f));
                Assert.That(Vector3.Distance(shrubB09.transform.position, new Vector3(-68.05f, 0f, 62.35f)), Is.LessThan(0.01f));

                // Colliders reside under overlay/Colliders, never Visuals
                Transform overlay = cityObj.transform.Find(SoraZoningRuntime.OverlayRootName);
                Assert.That(overlay.Find(SoraZoningRuntime.VisualsName).GetComponentsInChildren<Collider>(true), Is.Empty);
                var colliders = overlay.Find(SoraZoningRuntime.CollidersName).GetComponentsInChildren<BoxCollider>(true);
                Assert.That(colliders.Any(c => c.name == "Col_Dumpster_1" && !c.isTrigger), Is.True);
                Assert.That(colliders.Count(c => c.name.StartsWith("Col_NoticeBoard_")), Is.EqualTo(3));
                Assert.That(colliders.Count(c => c.name.StartsWith("Col_Trunk_")), Is.EqualTo(3));
                Assert.That(dumpster.GetComponentsInChildren<Collider>(true), Is.Empty);
            }
            finally
            {
                Object.DestroyImmediate(worldObj);
                Object.DestroyImmediate(ownerObj);
            }
        }
    }
}
