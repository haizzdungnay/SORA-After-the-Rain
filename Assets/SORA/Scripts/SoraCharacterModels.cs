using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sora.AfterTheRain.Demo
{
    public static class SoraCharacterModels
    {
        public const string ResourceFolder = "SoraCharacters/";
        public const string LocalNtrControllerResource = ResourceFolder + "SoraNtrGameplay";
        public const string LocalNtrMaleControllerResource = ResourceFolder + "SoraNtrMaleGameplay";

        public static RuntimeAnimatorController LoadLocalNtrController() =>
            Resources.Load<RuntimeAnimatorController>(LocalNtrControllerResource);

        public static RuntimeAnimatorController LoadLocalNtrController(int twinIndex)
        {
            if (twinIndex == 0)
            {
                var male = Resources.Load<RuntimeAnimatorController>(LocalNtrMaleControllerResource);
                if (male != null) return male;
            }
            return LoadLocalNtrController();
        }

        public static bool IsLocalNtr(string id) =>
            id == "ShinanoServantNTR" || id == "ShinanoClothNTR" || id == "RenNTR" || id == "KevinNTR";

        public sealed class Model
        {
            public readonly string Id;
            public readonly int TwinIndex;
            public readonly float Height;
            public string Label
            {
                get
                {
                    string label = Id == "MaleRover" ? "Male Rover" : Id;
                    if (Id == "ShinanoServantNTR") label = "Shinano Servant (NTR local)";
                    if (Id == "ShinanoClothNTR") label = "Shinano Cloth (NTR local)";
                    if (Id == "RenNTR") label = "Ren (NTR local)";
                    if (Id == "KevinNTR") label = "Kevin (NTR local)";
                    return label + " | " + Mathf.RoundToInt(Height * 100) + " cm";
                }
            }
            public GameObject Prefab => Resources.Load<GameObject>(ResourceFolder + Id);

            internal Model(string id, int twinIndex, float height) { Id = id; TwinIndex = twinIndex; Height = height; }
        }

        public static readonly IReadOnlyList<Model> All = Array.AsReadOnly(new[]
        {
            new Model("Chisa", 1, 1.65f), new Model("Citlali", 1, 1.52f),
            new Model("Denia", 1, 1.58f), new Model("Lynae", 1, 1.65f),
            new Model("MaleRover", 0, 1.80f), new Model("Zhongli", 0, 1.80f)
        });

        public static readonly IReadOnlyList<Model> LocalOnly = Array.AsReadOnly(new[]
        {
            new Model("ShinanoClothNTR", 1, 1.65f), new Model("ShinanoServantNTR", 1, 1.65f),
            new Model("RenNTR", 0, 1.78f), new Model("KevinNTR", 0, 1.82f)
        });

        public static Model Find(string id)
        {
            foreach (var model in ForSelection()) if (model.Id == id) return model;
            return null;
        }

        public static IEnumerable<Model> ForSelection()
        {
            foreach (var model in All) yield return model;
            foreach (var model in LocalOnly) yield return model;
        }

        public static bool IsAllowed(int twinIndex, string id) => Find(id)?.TwinIndex == twinIndex;
    }
}
