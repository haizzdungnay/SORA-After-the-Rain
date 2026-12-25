using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace Sora.AfterTheRain.Demo
{
    public sealed class SoraZoningPoint2
    {
        public float X;
        public float Z;

        public SoraZoningPoint2() { }

        public SoraZoningPoint2(float x, float z)
        {
            X = x;
            Z = z;
        }
    }

    public sealed class SoraZoningLot
    {
        public string Id;
        public float X;
        public float Z;
        public float Dx;
        public float Dz;
        public string Face;
        public string Front;
        public SoraZoningPoint2 Origin;
        public float ScaleX, ScaleY, ScaleZ;
        public float DoorX;
        public float DoorZ;
        public string Model;
        public string BlockId;
    }

    public sealed class SoraZoningLane
    {
        public string Id;
        public float Width;
        public readonly List<SoraZoningPoint2> Points = new List<SoraZoningPoint2>();
        public string BlockId;
    }

    public sealed class SoraZoningProp
    {
        public string Id;
        public string Action;
        public float X;
        public float Y;
        public float Z;
        public float Yaw;
        public float Dx;
        public float Dz;
        public string Model;
        public string BlockId;
    }

    public sealed class SoraZoningExtraProp
    {
        public SoraZoningPoint2 Origin;
        public string Lot;
        public float Scale;
        public string Id;
        public string Action;
        public string Model;
        public float X;
        public float Y;
        public float Z;
        public float Yaw;
        public float Dx;
        public float Dy;
        public float Dz;
        public string Collision;
        public string BlockId;
    }

    public sealed class SoraZoningYard
    {
        public string Id;
        public float X;
        public float Z;
        public float Dx;
        public float Dz;
        public string Use;
        public string BlockId;
    }

    public sealed class SoraZoningLayout
    {
        public string BlockId;
        public string SourceId;
        internal SoraCityFrontages.Site[] Sites;
        public readonly List<SoraZoningLot> Lots = new List<SoraZoningLot>();
        public readonly List<SoraZoningLane> Lanes = new List<SoraZoningLane>();
        public readonly List<SoraZoningProp> Props = new List<SoraZoningProp>();
        public readonly List<SoraZoningExtraProp> ExtraProps = new List<SoraZoningExtraProp>();
        public readonly List<SoraZoningYard> Yards = new List<SoraZoningYard>();
    }

    public sealed class SoraZoningModelPart
    {
        public string Name;
        public string Source;
        public float LocalX;
        public float LocalY;
        public float LocalZ;
        public float RotX;
        public float RotY;
        public float RotZ;
        public float ScaleX = 1f;
        public float ScaleY = 1f;
        public float ScaleZ = 1f;
        public string Material;
    }

    public sealed class SoraZoningModelSpec
    {
        public string Id;
        public string Source;
        public float SizeX;
        public float SizeY;
        public float SizeZ;
        public string Front;
        public float GroundY;
        public float DoorX;
        public float DoorY;
        public float DoorZ;
        public readonly List<SoraZoningModelPart> Parts = new List<SoraZoningModelPart>();
        public string Rights;
    }

    public sealed class SoraZoningAnchorBox
    {
        public string Name;
        public float CenterX;
        public float CenterY;
        public float CenterZ;
        public float SizeX;
        public float SizeY;
        public float SizeZ;
        public bool Cover;
        public string Finish;
    }

    public sealed class SoraZoningAnchor
    {
        public string Id;
        public string Model;
        public float BaseY;
        public float DoorX;
        public float DoorY;
        public float DoorZ;
        public string Front;
        public float YawFix;
        public readonly List<SoraZoningAnchorBox> Boxes = new List<SoraZoningAnchorBox>();
        public string Decision;
        public string Evidence;
    }

    public sealed class SoraZoningOldVehicle
    {
        public string Id;
        public string Model;
        public string Action;
        public readonly List<string> Parts = new List<string>();
    }

    public sealed class SoraZoningParkingSpot
    {
        public string Id;
        public string Model;
        public float X;
        public float Y;
        public float Z;
        public float Yaw;
        public float Dx;
        public float Dy = 1.85f;
        public float Dz;
    }

    public sealed class SoraZoningVehicles
    {
        public readonly List<SoraZoningOldVehicle> Old = new List<SoraZoningOldVehicle>();
        public readonly List<SoraZoningParkingSpot> Parking = new List<SoraZoningParkingSpot>();
    }

    public sealed class SoraZoningPlacedItem
    {
        public SoraZoningPoint2 Origin;
        public float Rise, Sag, Scale;
        public string Side;
        public UnityEngine.Vector3 A, B;
        public string Id;
        public string Type;
        public float X;
        public float Y;
        public float Z;
        public float Yaw;
        public float Dx;
        public float Dy;
        public float Dz;
        public string Source;
        public string Material;
        public string Collision;
    }

    public sealed class SoraZoningStreetSegment
    {
        public string Id;
        public float Width;
        public float WalkLeft;
        public float WalkRight;
        public readonly List<SoraZoningPlacedItem> Items = new List<SoraZoningPlacedItem>();
    }

    public sealed class SoraZoningStreetNode
    {
        public string Id;
        public float X;
        public float Z;
        public readonly List<SoraZoningPlacedItem> Items = new List<SoraZoningPlacedItem>();
    }

    public sealed class SoraZoningStreets
    {
        public readonly List<SoraZoningStreetSegment> Segments = new List<SoraZoningStreetSegment>();
        public readonly List<SoraZoningStreetNode> Nodes = new List<SoraZoningStreetNode>();
    }

    public sealed class SoraZoningRimGroup
    {
        public readonly List<SoraZoningPlacedItem> Marks = new();
        public string Id;
        public readonly List<SoraZoningPlacedItem> Items = new List<SoraZoningPlacedItem>();
    }

    public sealed class SoraZoningRim
    {
        public readonly List<SoraZoningRimGroup> Sides = new List<SoraZoningRimGroup>();
        public readonly List<SoraZoningRimGroup> Ends = new List<SoraZoningRimGroup>();
        public readonly List<SoraZoningRimGroup> Corners = new List<SoraZoningRimGroup>();
    }

    public sealed class SoraZoningPackage
    {
        public int Schema;
        public string Id;
        public readonly Dictionary<string, SoraZoningLayout> Layouts =
            new Dictionary<string, SoraZoningLayout>(StringComparer.Ordinal);
        public readonly Dictionary<string, SoraZoningModelSpec> Models =
            new Dictionary<string, SoraZoningModelSpec>(StringComparer.Ordinal);
        public readonly Dictionary<string, SoraZoningAnchor> Anchors =
            new Dictionary<string, SoraZoningAnchor>(StringComparer.Ordinal);
        public SoraZoningVehicles Vehicles;
        public SoraZoningStreets Streets;
        public SoraZoningRim Rim;
        public readonly List<string> SourceFiles = new List<string>();
        public SoraZoningValidationResult Validation = new SoraZoningValidationResult();
    }

    public sealed class SoraZoningLoadOptions
    {
        public HashSet<string> BlockFilter;
        public bool IncludeOptionalH2Vans;
        public HashSet<string> EnabledOptionalVehicleIds;
        public bool ScopeAnchorsToActiveBlocks = true;
        public string AllowedAssetRoot;
        public bool AllowPrivateGlbLoading = true;
        public bool EnforceStrictCanonicalIds = true;

        public bool AllowsBlock(string blockId)
        {
            if (BlockFilter == null || BlockFilter.Count == 0) return true;
            return !string.IsNullOrEmpty(blockId) && BlockFilter.Contains(blockId);
        }

        public bool IsOptionalVehicleEnabled(string vehicleId)
        {
            if (string.IsNullOrEmpty(vehicleId)) return false;
            if (EnabledOptionalVehicleIds != null && EnabledOptionalVehicleIds.Contains(vehicleId)) return true;
            return IncludeOptionalH2Vans;
        }
    }

    public sealed class SoraZoningValidationResult
    {
        public readonly List<string> Errors = new List<string>();
        public readonly List<string> Warnings = new List<string>();
        public bool IsValid => Errors.Count == 0;

        public void AddError(string message)
        {
            if (!string.IsNullOrEmpty(message)) Errors.Add(message);
        }

        public void AddWarning(string message)
        {
            if (!string.IsNullOrEmpty(message)) Warnings.Add(message);
        }
    }

    public sealed class SoraZoningApplyReport
    {
        public bool Applied;
        public bool AlreadyApplied;
        public int ActiveBlockCount;
        public int LotsUpdated;
        public int LotsCreated;
        public int LotsSkippedMart;
        public int AnchorsApplied;
        public int LanesCreated;
        public int YardsCreated;
        public int PropsRemoved;
        public int PropsMoved;
        public int PropsKept;
        public int ExtraPropsCreated;
        public int VehiclesWithdrawn;
        public int OptionalVansDisabled;
        public int OptionalVansEnabled;
        public int ParkingSpotsCreated;
        public int StreetItemsCreated;
        public int RimItemsCreated;
        public int FallbackModelsUsed;
        public int SolidCollidersCreated;
        public int RainCoversCreated;
        public int PendingGlbUpgrades;
        public readonly List<string> SkippedOccupiedIds = new List<string>();
        public readonly List<string> Warnings = new List<string>();
        public readonly List<string> Errors = new List<string>();
    }

    public sealed class CanonicalPropSource
    {
        public readonly string Id;
        public readonly string Block;
        public readonly string Cluster;
        public readonly string ObjectName;
        public readonly float X;
        public readonly float Z;

        public CanonicalPropSource(string id, string block, string cluster, string objectName, float x, float z)
        {
            Id = id;
            Block = block;
            Cluster = cluster;
            ObjectName = objectName;
            X = x;
            Z = z;
        }
    }

    public sealed class RimParkingPocket
    {
        public readonly string Id;
        public readonly float X;
        public readonly float Z;
        public readonly float Dx;
        public readonly float Dz;

        public RimParkingPocket(string id, float x, float z, float dx, float dz)
        {
            Id = id;
            X = x;
            Z = z;
            Dx = dx;
            Dz = dz;
        }
    }

    /// <summary>
    /// Pure C# math, path-safety, coordinate conversion and canonical lookup helpers
    /// for SORA zoning packages (schema = 1, Unity world metres: +X East, +Z North).
    /// </summary>
    public static class SoraZoningMath
    {
        public const int ExpectedSchema = 1;
        public const float DefaultTwinPadding = 0.31f;

        // SORA MART protected apron/entrance strip: X [-7.2, 7.2], Z [-8.0, -5.0].
        public const float MartNoBuildMinX = -7.2f;
        public const float MartNoBuildMaxX = 7.2f;
        public const float MartNoBuildMinZ = -8.0f;
        public const float MartNoBuildMaxZ = -5.0f;

        public static readonly Regex BlockIdRegex = new Regex(@"\AB0[1-9]\z", RegexOptions.Compiled);
        public static readonly Regex LotIdRegex = new Regex(
            @"\A(?:(?:NE|NW|SE|SW)-0[1-4]|NHA-(?:0[1-9]|10)|B0[36789]-(?:(?:[NSEW]-[1-3])|(?:INNER-[12]))|B0[1245]-[A-D])\z",
            RegexOptions.Compiled);
        public static readonly Regex NewLotIdRegex = new Regex(@"\AB0[1245]-[A-D]\z", RegexOptions.Compiled);
        public static readonly Regex LaneIdRegex = new Regex(@"\AB0[1-9]-[1-9][0-9]*\z", RegexOptions.Compiled);
        public static readonly Regex PropIdRegex = new Regex(@"\AP0(?:0[1-9]|[1-4][0-9]|50)\z", RegexOptions.Compiled);
        public static readonly Regex SafeIdRegex = new Regex(@"\A[A-Za-z0-9][A-Za-z0-9_.-]{0,63}\z", RegexOptions.Compiled);
        public static readonly Regex OldVehicleIdRegex = new Regex(
            @"\A(?:B0[36789]-PARK-[01]|EDGE_(?:WEST|EAST|SOUTH|NORTH)_[0-7]|Car-(?:8\.5|-16\.5|31\.5))\z",
            RegexOptions.Compiled);
        public static readonly Regex StreetSegmentIdRegex = new Regex(@"\A[HV][1-4]-[0-4]\z", RegexOptions.Compiled);
        public static readonly Regex StreetNodeIdRegex = new Regex(@"\AV[1-4]-H[1-4]\z", RegexOptions.Compiled);
        public static readonly Regex RoadEndIdRegex = new Regex(
            @"\A(?:ROAD_END_(?:WEST|EAST|SOUTH|NORTH)_(?:-45|0|45|90)|[HV][1-4]-[04])\z",
            RegexOptions.Compiled);
        public static readonly Regex RimCornerIdRegex = new Regex(
            @"\A(?:NW|NE|SW|SE|CORNER_(?:NW|NE|SW|SE))\z",
            RegexOptions.Compiled);

        public static readonly HashSet<string> RimSideIds = new HashSet<string>(StringComparer.Ordinal)
        {
            "H1-1-S", "H1-2-S", "H1-3-S",
            "H4-1-N", "H4-2-N", "H4-3-N",
            "V1-1-W", "V1-2-W", "V1-3-W",
            "V4-1-E", "V4-2-E", "V4-3-E"
        };

        public static readonly RimParkingPocket[] ReservedRimParkingPockets =
        {
            new RimParkingPocket("H4-2", -2.1f, 87.5f, 4.9f, 2.3f),
            new RimParkingPocket("V4-2", 71.5f, 7.1f, 2.3f, 4.9f),
            new RimParkingPocket("H1-3", 36.1f, -66.5f, 4.9f, 2.3f),
            new RimParkingPocket("V1-2", -82.5f, 13.9f, 2.3f, 4.9f)
        };

        public static readonly CanonicalPropSource[] CanonicalPropSources =
        {
            new CanonicalPropSource("P001", "B01", "B01-yard", "Bamboo", 38.81f, -36.28f),
            new CanonicalPropSource("P002", "B01", "B01-yard", "Garden bed", 37.49f, -36.25f),
            new CanonicalPropSource("P003", "B01", "B01-yard", "Trunk", 37.49f, -36.25f),
            new CanonicalPropSource("P004", "B01", "B01-yard", "Vegetable stall", 38.96f, -38.76f),
            new CanonicalPropSource("P005", "B02", "B02-yard", "Garden bed", 39.0f, 14.02f),
            new CanonicalPropSource("P006", "B02", "B02-yard", "Mail", 41.52f, 12.5f),
            new CanonicalPropSource("P007", "B02", "B02-yard", "Side wall", 39.48f, 12.5f),
            new CanonicalPropSource("P008", "B02", "B02-yard", "Trunk", 39.0f, 14.02f),
            new CanonicalPropSource("P009", "B02", "V3-2-E", "Bamboo", 26.86f, -2.07f),
            new CanonicalPropSource("P010", "B02", "V3-2-E", "Garden bed", 25.15f, -2.01f),
            new CanonicalPropSource("P011", "B03", "district.tsv #298", "Broadleaf", 56.98f, 47.705f),
            new CanonicalPropSource("P012", "B03", "district.tsv #299", "Shrub", 57.18f, 47.705f),
            new CanonicalPropSource("P013", "B03", "district.tsv #300", "Planter", 57.52f, 48.855f),
            new CanonicalPropSource("P014", "B04", "B04-yard", "Collection", -7.8f, -33.04f),
            new CanonicalPropSource("P015", "B04", "B04-yard", "Garden bed", -6.96f, -31.02f),
            new CanonicalPropSource("P016", "B04", "B04-yard", "Garden entrance", -8.46f, -31.57f),
            new CanonicalPropSource("P017", "B04", "B04-yard", "Garden wall", -8.46f, -34.17f),
            new CanonicalPropSource("P018", "B04", "V2-1-E", "Garden bed", -20.51f, -28.67f),
            new CanonicalPropSource("P019", "B04", "V2-1-E", "Garden bed", -11.55f, -38.84f),
            new CanonicalPropSource("P020", "B04", "V2-1-E", "Trunk", -11.55f, -38.84f),
            new CanonicalPropSource("P021", "B05", "B05-yard", "Collection", -11.3f, 8.83f),
            new CanonicalPropSource("P022", "B05", "B05-yard", "Garden bed", -10.77f, 12.01f),
            new CanonicalPropSource("P023", "B05", "B05-yard", "Garden bed", -4.69f, 16.03f),
            new CanonicalPropSource("P024", "B05", "B05-yard", "Gate", -0.6f, 16.03f),
            new CanonicalPropSource("P025", "B05", "B05-yard", "Side screen", -11.97f, 11.92f),
            new CanonicalPropSource("P026", "B05", "B05-yard", "Trunk", -10.77f, 12.01f),
            new CanonicalPropSource("P027", "B05", "B05-yard", "Yard wall", -11.97f, 9.35f),
            new CanonicalPropSource("P028", "B06", "district.tsv #324", "Pine", -22.98f, 54.595f),
            new CanonicalPropSource("P029", "B06", "district.tsv #325", "Shrub", -23.18f, 54.595f),
            new CanonicalPropSource("P030", "B06", "district.tsv #334", "Broadleaf", -22.98f, 56.405f),
            new CanonicalPropSource("P031", "B06", "district.tsv #335", "Shrub", -23.18f, 56.405f),
            new CanonicalPropSource("P032", "B07", "district.tsv #495", "Broadleaf", -55.245f, -17.02f),
            new CanonicalPropSource("P033", "B07", "district.tsv #496", "Shrub", -55.245f, -16.82f),
            new CanonicalPropSource("P034", "B07", "district.tsv #499", "AC", -54.545f, -17.27f),
            new CanonicalPropSource("P035", "B07", "district.tsv #509", "Pine", -56.755f, -17.02f),
            new CanonicalPropSource("P036", "B07", "district.tsv #510", "Shrub", -56.755f, -16.82f),
            new CanonicalPropSource("P037", "B07", "district.tsv #534", "Broadleaf", -55.245f, -51.98f),
            new CanonicalPropSource("P038", "B07", "district.tsv #535", "Shrub", -55.245f, -52.18f),
            new CanonicalPropSource("P039", "B07", "district.tsv #544", "Pine", -56.755f, -51.98f),
            new CanonicalPropSource("P040", "B07", "district.tsv #545", "Shrub", -56.755f, -52.18f),
            new CanonicalPropSource("P041", "B08", "H2-1-N", "Mail", -45.0f, -6.73f),
            new CanonicalPropSource("P042", "B08", "district.tsv #625", "Broadleaf", -55.245f, 27.98f),
            new CanonicalPropSource("P043", "B08", "district.tsv #626", "Shrub", -55.245f, 28.18f),
            new CanonicalPropSource("P044", "B08", "district.tsv #629", "AC", -54.545f, 27.73f),
            new CanonicalPropSource("P045", "B08", "district.tsv #640", "Pine", -56.755f, 27.98f),
            new CanonicalPropSource("P046", "B08", "district.tsv #641", "Shrub", -56.755f, 28.18f),
            new CanonicalPropSource("P047", "B09", "V1-3-E", "Low hedge", -64.12f, 55.48f),
            new CanonicalPropSource("P048", "B09", "district.tsv #825", "Broadleaf", -33.02f, 63.295f),
            new CanonicalPropSource("P049", "B09", "district.tsv #826", "Shrub", -32.82f, 63.295f),
            new CanonicalPropSource("P050", "B09", "district.tsv #827", "FlowerPot", -32.48f, 62.145f)
        };

        private static readonly Dictionary<string, CanonicalPropSource> PropSourceById = BuildPropSourceMap();

        private static Dictionary<string, CanonicalPropSource> BuildPropSourceMap()
        {
            var map = new Dictionary<string, CanonicalPropSource>(StringComparer.Ordinal);
            for (int i = 0; i < CanonicalPropSources.Length; i++)
                map[CanonicalPropSources[i].Id] = CanonicalPropSources[i];
            return map;
        }

        public static CanonicalPropSource FindCanonicalProp(string propId)
        {
            if (string.IsNullOrEmpty(propId)) return null;
            CanonicalPropSource src;
            return PropSourceById.TryGetValue(propId, out src) ? src : null;
        }

        public static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        public static float NormalizeAngle(float degrees)
        {
            float a = degrees % 360f;
            if (a < 0f) a += 360f;
            return a;
        }

        public static bool TryFaceToYaw(string face, out float yaw)
        {
            yaw = 0f;
            if (string.IsNullOrEmpty(face)) return false;
            switch (face)
            {
                case "N": yaw = 0f; return true;
                case "E": yaw = 90f; return true;
                case "S": yaw = 180f; return true;
                case "W": yaw = 270f; return true;
                default: return false;
            }
        }

        public static float FaceToYaw(string face)
        {
            float yaw;
            if (!TryFaceToYaw(face, out yaw))
                throw new ArgumentException("Invalid cardinal face: " + face, nameof(face));
            return yaw;
        }

        public static bool TryLocalFrontToYaw(string front, out float yaw)
        {
            yaw = 0f;
            if (string.IsNullOrEmpty(front)) return false;
            switch (front)
            {
                case "+Z": yaw = 0f; return true;
                case "+X": yaw = 90f; return true;
                case "-Z": yaw = 180f; return true;
                case "-X": yaw = 270f; return true;
                default: return false;
            }
        }

        public static float LocalFrontToYaw(string front)
        {
            float yaw;
            if (!TryLocalFrontToYaw(front, out yaw))
                throw new ArgumentException("Invalid local front axis: " + front, nameof(front));
            return yaw;
        }

        public static string DefaultLocalFrontForModel(string modelId)
        {
            if (string.Equals(modelId, "House_08", StringComparison.Ordinal)) return "-Z";
            return "+Z";
        }

        /// <summary>
        /// Computes Unity world yaw exactly once so House_08 (-Z local front) is never double-flipped.
        /// </summary>
        public static float ComputeWorldYaw(string targetFace, string modelLocalFront, float yawFix)
        {
            float targetYaw = FaceToYaw(targetFace);
            float localYaw = LocalFrontToYaw(string.IsNullOrEmpty(modelLocalFront) ? "+Z" : modelLocalFront);
            return NormalizeAngle(targetYaw - localYaw + yawFix);
        }

        /// <summary>
        /// Drops model root according to contract: groundY - baseY * scaleY.
        /// </summary>
        public static float ComputeAnchoredWorldY(float groundY, float baseY, float scaleY)
        {
            return groundY - baseY * scaleY;
        }

        public static bool IsPointInsideSolidXZ(
            float px, float pz,
            float bx, float bz, float bdx, float bdz,
            float padding = DefaultTwinPadding)
        {
            return Math.Abs(px - bx) < bdx * 0.5f + padding &&
                   Math.Abs(pz - bz) < bdz * 0.5f + padding;
        }

        public static bool BoxesOverlapXZ(
            float ax, float az, float adx, float adz,
            float bx, float bz, float bdx, float bdz,
            float epsilon = 0.001f)
        {
            return Math.Abs(ax - bx) < (adx + bdx) * 0.5f - epsilon &&
                   Math.Abs(az - bz) < (adz + bdz) * 0.5f - epsilon;
        }

        public static bool IsInMartNoBuildZone(float x, float z, float dx, float dz)
        {
            float minX = x - dx * 0.5f;
            float maxX = x + dx * 0.5f;
            float minZ = z - dz * 0.5f;
            float maxZ = z + dz * 0.5f;
            return maxX > MartNoBuildMinX + 0.001f && minX < MartNoBuildMaxX - 0.001f &&
                   maxZ > MartNoBuildMinZ + 0.001f && minZ < MartNoBuildMaxZ - 0.001f;
        }

        public static string ResolveMinivanId(float x, float z)
        {
            if (Math.Abs(x - 8.5f) < 0.25f && Math.Abs(z + 9.2f) < 0.25f) return "Car-8.5";
            if (Math.Abs(x + 16.5f) < 0.25f && Math.Abs(z + 14.8f) < 0.25f) return "Car--16.5";
            if (Math.Abs(x - 31.5f) < 0.25f && Math.Abs(z + 9.2f) < 0.25f) return "Car-31.5";
            return null;
        }

        public static string InferBlockForLotId(string lotId)
        {
            if (string.IsNullOrEmpty(lotId)) return null;
            if (lotId.StartsWith("B0", StringComparison.Ordinal) && lotId.Length >= 3)
                return lotId.Substring(0, 3);
            if (lotId.StartsWith("NE-", StringComparison.Ordinal)) return "B05";
            if (lotId.StartsWith("NW-", StringComparison.Ordinal)) return "B02";
            if (lotId.StartsWith("SE-", StringComparison.Ordinal)) return "B04";
            if (lotId.StartsWith("SW-", StringComparison.Ordinal)) return "B01";
            switch (lotId)
            {
                case "NHA-01":
                case "NHA-07": return "B05";
                case "NHA-02":
                case "NHA-05": return "B04";
                case "NHA-03":
                case "NHA-08":
                case "NHA-10": return "B02";
                case "NHA-04":
                case "NHA-06":
                case "NHA-09": return "B01";
                default: return null;
            }
        }

        public static string InferBlockForLaneId(string laneId)
        {
            if (string.IsNullOrEmpty(laneId) || laneId.Length < 4) return null;
            string prefix = laneId.Substring(0, 3);
            return BlockIdRegex.IsMatch(prefix) ? prefix : null;
        }

        /// <summary>
        /// Ensures relative asset paths cannot traverse outside allowedRoot or use absolute/drive/UNC prefixes.
        /// </summary>
        public static bool TryResolveSafeRelativePath(string allowedRoot, string relativePath, out string fullPath)
        {
            fullPath = null;
            if (string.IsNullOrWhiteSpace(allowedRoot) || string.IsNullOrWhiteSpace(relativePath))
                return false;
            if (relativePath.IndexOf('\0') >= 0) return false;
            string normalized = relativePath.Replace('\\', '/');
            if (normalized.StartsWith("/", StringComparison.Ordinal) ||
                normalized.StartsWith("~", StringComparison.Ordinal) ||
                Path.IsPathRooted(relativePath) ||
                normalized.Contains(":"))
                return false;

            string[] parts = normalized.Split('/');
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i] == "..") return false;
            }

            try
            {
                string rootFull = Path.GetFullPath(allowedRoot);
                if (!rootFull.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal) &&
                    !rootFull.EndsWith(Path.AltDirectorySeparatorChar.ToString(), StringComparison.Ordinal))
                    rootFull += Path.DirectorySeparatorChar;
                string candidate = Path.GetFullPath(Path.Combine(rootFull, relativePath));
                if (!candidate.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase))
                    return false;
                fullPath = candidate;
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
