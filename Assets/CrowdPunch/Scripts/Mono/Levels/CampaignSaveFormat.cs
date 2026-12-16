using System;
using System.Collections.Generic;
using System.Text.Json;
using CrowdPunch.Components;

namespace CrowdPunch.Mono.Levels
{
    // LOOP-007, SCORE-001. Validate the v1 envelope separately from optional records.
    internal static class CampaignSaveFormat
    {
        [Serializable]
        internal sealed class Save
        {
            public int version;
            public long resetTicks;
            public List<string> resetLineage;
            [NonSerialized] public bool preserveOriginal;
            public string Generation => resetLineage is { Count: > 0 } ? resetLineage[resetLineage.Count - 1]
                : resetTicks.ToString(System.Globalization.CultureInfo.InvariantCulture);
            public List<string> completed;
            public List<BestClear> bestClears;

            public static Save Empty() => new() { version = 1, completed = new(), bestClears = new() };
        }

        [Serializable]
        internal struct BestClear
        {
            public string id;
            public LevelClearScore score;
        }

        // LOOP-007 / PI-01. Read the actual tokens that govern progression and reset precedence.
        // JsonUtility can normalize a missing or mis-typed completion array to an empty list.
        internal static bool TryParse(string json, out Save saved, out bool malformed)
        {
            saved = null;
            malformed = true;
            try
            {
                using var document = JsonDocument.Parse(json);
                if (document.RootElement.ValueKind != JsonValueKind.Object) return false;
                JsonElement version = default, reset = default, completed = default, lineage = default;
                bool extra = false;
                foreach (var field in document.RootElement.EnumerateObject())
                {
                    switch (field.Name)
                    {
                        case "version":
                            if (version.ValueKind != JsonValueKind.Undefined) return false;
                            version = field.Value;
                            break;
                        case "resetTicks":
                            if (reset.ValueKind != JsonValueKind.Undefined) return false;
                            reset = field.Value;
                            break;
                        case "completed":
                            if (completed.ValueKind != JsonValueKind.Undefined) return false;
                            completed = field.Value;
                            break;
                        case "resetLineage":
                            if (lineage.ValueKind != JsonValueKind.Undefined) return false;
                            lineage = field.Value;
                            break;
                        case "bestClears": break;
                        default: extra = true; break;
                    }
                }

                if (version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out int schema)) return false;
                if (schema != 1)
                {
                    malformed = false;
                    return false;
                }
                long resetTicks = 0;
                if (reset.ValueKind != JsonValueKind.Undefined &&
                    (reset.ValueKind != JsonValueKind.Number || !reset.TryGetInt64(out resetTicks)
                        || resetTicks < 0 || resetTicks > DateTime.MaxValue.Ticks)) return false;
                if (completed.ValueKind != JsonValueKind.Array) return false;
                var ids = new List<string>(completed.GetArrayLength());
                foreach (var entry in completed.EnumerateArray())
                {
                    if (entry.ValueKind != JsonValueKind.String) return false;
                    string id = entry.GetString();
                    if (string.IsNullOrWhiteSpace(id)) return false;
                    if (!ids.Contains(id)) ids.Add(id);
                }

                var parsed = Save.Empty();
                parsed.resetTicks = resetTicks;
                parsed.completed = ids;
                parsed.preserveOriginal = extra;
                if (lineage.ValueKind != JsonValueKind.Undefined)
                {
                    if (lineage.ValueKind != JsonValueKind.Array) return false;
                    parsed.resetLineage = new List<string>();
                    foreach (var token in lineage.EnumerateArray())
                    {
                        if (resetTicks == 0 || token.ValueKind != JsonValueKind.String) return false;
                        string value = token.GetString();
                        if (!Guid.TryParseExact(value, "N", out _) &&
                            (!long.TryParse(value, out long ticks) || ticks <= 0 || ticks >= resetTicks)) return false;
                        if (parsed.resetLineage.Contains(value)) return false;
                        parsed.resetLineage.Add(value);
                    }
                    if (parsed.resetLineage.Count != 0 && !Guid.TryParseExact(parsed.Generation, "N", out _)) return false;
                }

                // SCORE-001. A bad optional record cannot invalidate the completion list.
                foreach (var field in document.RootElement.EnumerateObject())
                {
                    if (field.Name != "bestClears") continue;
                    if (field.Value.ValueKind != JsonValueKind.Array) { parsed.preserveOriginal = true; continue; }
                    foreach (var entry in field.Value.EnumerateArray())
                    {
                        if (TryScore(entry, parsed, out BestClear best)) RecordBest(parsed, best);
                        else parsed.preserveOriginal = true;
                    }
                }
                saved = parsed;
                malformed = false;
                return true;
            }
            catch (Exception exception) when (exception is JsonException or ArgumentException or InvalidOperationException)
            {
                return false;
            }
        }

        internal static bool ValidScore(LevelClearScore score) => score.IsScored && score.Defeats >= 0
            && score.Punches >= 0 && score.ObjectivePoints >= 0
            && (score.UsesObjectiveScoring || score.Defeats <= int.MaxValue / LevelClearScore.PointsPerDefeat);

        private static bool TryScore(JsonElement entry, Save parsed, out BestClear best)
        {
            best = default;
            if (entry.ValueKind != JsonValueKind.Object || !entry.TryGetProperty("id", out var id)
                || id.ValueKind != JsonValueKind.String || !parsed.completed.Contains(id.GetString())
                || !entry.TryGetProperty("score", out var score) || score.ValueKind != JsonValueKind.Object)
                return false;
            best.id = id.GetString();
            foreach (var field in entry.EnumerateObject())
                if (field.Name is not ("id" or "score")) parsed.preserveOriginal = true;

            var seen = new HashSet<string>();
            foreach (var field in score.EnumerateObject())
            {
                if (!seen.Add(field.Name)) return false;
                var value = field.Value;
                switch (field.Name)
                {
                    case "IsScored": best.score.IsScored = value.ValueKind == JsonValueKind.True; break;
                    case "UsesObjectiveScoring":
                        if (value.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) return false;
                        best.score.UsesObjectiveScoring = value.GetBoolean();
                        break;
                    case "Defeats": if (!Integer(value, out best.score.Defeats)) return false; break;
                    case "Punches": if (!Integer(value, out best.score.Punches)) return false; break;
                    case "ObjectivePoints": if (!Integer(value, out best.score.ObjectivePoints)) return false; break;
                    default: parsed.preserveOriginal = true; break;
                }
            }
            return ValidScore(best.score) && seen.Contains("Punches")
                && seen.Contains(best.score.UsesObjectiveScoring ? "ObjectivePoints" : "Defeats");

            static bool Integer(JsonElement value, out int result)
            {
                result = 0;
                return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out result);
            }
        }

        internal static bool RecordBest(Save target, BestClear best)
        {
            if (!best.score.IsScored || string.IsNullOrEmpty(best.id)) return false;
            int index = target.bestClears.FindIndex(entry => entry.id == best.id);
            if (index < 0) target.bestClears.Add(best);
            else if (best.score.IsBetterThan(target.bestClears[index].score)) target.bestClears[index] = best;
            else return false;
            return true;
        }
    }
}
