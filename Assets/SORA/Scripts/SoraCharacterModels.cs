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

        public static RuntimeAnimatorController LoadLocalNtrController(int twinIndex) =>
            Resources.Load<RuntimeAnimatorController>(twinIndex == 0 ? LocalNtrMaleControllerResource : LocalNtrControllerResource);

        public sealed class Model
        {
            public readonly string Id;
            public readonly int TwinIndex;
            public readonly float Height;
            public readonly string Label;
            public GameObject Prefab => Resources.Load<GameObject>(ResourceFolder + Id);

            internal Model(string id, string label, int twinIndex, float height)
            {
                Id = id;
                Label = label + " | " + Mathf.RoundToInt(height * 100) + " cm";
                TwinIndex = twinIndex;
                Height = height;
            }
        }

        public static readonly IReadOnlyList<Model> All = Array.AsReadOnly(new[]
        {
            new Model("RenNTR", "Ren", 0, 1.78f),
            new Model("KevinNTR", "Kevin", 0, 1.82f),
            new Model("ShinanoClothNTR", "Shinano Cloth", 1, 1.65f),
            new Model("ShinanoServantNTR", "Shinano Servant", 1, 1.65f)
        });

        public static Model Find(string id)
        {
            foreach (var model in All) if (model.Id == id) return model;
            return null;
        }

        // Schema 1 accepted these IDs. Only migrate them from their original twin's slot.
        internal static bool ValidSavedModel(int twin, string id) =>
            string.IsNullOrEmpty(id) || IsAllowed(twin, id) ||
            (twin == 0 && id is "MaleRover" or "Zhongli") ||
            (twin == 1 && id is "Chisa" or "Citlali" or "Denia" or "Lynae");

        public static bool IsAllowed(int twinIndex, string id) => Find(id)?.TwinIndex == twinIndex;
    }
}
