using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Json;
using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.Knowledge;

/// <summary>Turns a validated <see cref="GalaxyQuery"/> into the search body the service expects.</summary>
internal static class SpanshRequest
{
    public static string Search(GalaxyQuery query, DateTimeOffset? now = null)
    {
        var buffer = new ArrayBufferWriter<byte>();

        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = false }))
        {
            writer.WriteStartObject();

            writer.WriteStartObject("filters");

            WriteCriteria(writer, GalaxySearchKind.Systems, query.Criteria);
            WriteReportAge(writer, "updated_at", query.MaxReportAgeHours, now);

            writer.WriteEndObject();

            WriteSort(writer, query.Sort);

            writer.WriteNumber("size", query.Size);
            writer.WriteNumber("page", query.Page - 1);

            WriteReference(writer, query.ReferenceSystem, query.ReferencePosition);

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>
    /// Writes each criterion under its key on <paramref name="kind"/>, in its filter's shape, leaving out those checked
    /// on the rows returned.
    /// </summary>
    public static void WriteCriteria(Utf8JsonWriter writer, GalaxySearchKind kind, IReadOnlyList<GalaxyCriterion> criteria)
    {
        criteria = [.. criteria.Where(criterion => !criterion.Filter.CheckedOnRows)];

        foreach (var criterion in criteria.Where(criterion => criterion.Filter.Presence is null))
        {
            // The service's own key, which is not always the word d47 offers for it — "state" is sent as
            // controlling_minor_faction_state, because the field actually called "state" is honoured and
            // matches nothing.
            writer.WriteStartObject(criterion.Filter.FieldOn(kind));

            if (criterion.Filter.Within is { } within)
            {
                writer.WriteStartObject(within);
                WriteShape(writer, criterion);
                writer.WriteEndObject();
            }
            else
            {
                WriteShape(writer, criterion);
            }

            writer.WriteEndObject();
        }

        WritePresence(writer, kind, [.. criteria.Where(criterion => criterion.Filter.Presence is not null)]);
    }

    /// <summary>Every presence criterion as one array element, so together they match one faction.</summary>
    private static void WritePresence(Utf8JsonWriter writer, GalaxySearchKind kind, IReadOnlyList<GalaxyCriterion> presence)
    {
        if (presence.Count == 0)
        {
            return;
        }

        writer.WriteStartArray(presence[0].Filter.FieldOn(kind));
        writer.WriteStartObject();

        foreach (var criterion in presence)
        {
            writer.WriteStartObject(criterion.Filter.Presence!);
            WriteShape(writer, criterion);
            writer.WriteEndObject();
        }

        writer.WriteEndObject();
        writer.WriteEndArray();
    }

    /// <summary>The body of one criterion's object, in its filter's shape.</summary>
    private static void WriteShape(Utf8JsonWriter writer, GalaxyCriterion criterion)
    {
        switch (criterion.Filter.Kind)
        {
            case GalaxyFilterKind.Choice or GalaxyFilterKind.Name:
                writer.WriteStartArray("value");

                foreach (var choice in criterion.Choices)
                {
                    writer.WriteStringValue(choice);
                }

                writer.WriteEndArray();
                break;

            case GalaxyFilterKind.Flag:
                writer.WriteStartArray("value");
                writer.WriteStringValue("true");
                writer.WriteEndArray();
                break;

            case GalaxyFilterKind.Comparison:
                var largest = criterion.Filter.Largest ?? UnboundedMax;
                writer.WriteStartArray("value");
                writer.WriteStringValue(Number(Math.Min(criterion.Min ?? 0, largest)));
                writer.WriteStringValue(Number(Math.Min(criterion.Max ?? largest, largest)));
                writer.WriteEndArray();
                writer.WriteString("comparison", "<=>");
                break;

            default:
                // Both ends are always written, with an absent bound becoming the widest value that still
                // means "unbounded".
                writer.WriteString("min", Number(criterion.Min ?? 0));
                writer.WriteString("max", Number(criterion.Max ?? UnboundedMax));
                break;
        }
    }

    /// <summary>The station search body.</summary>
    /// <param name="colonised">
    /// Sends <c>system_is_colonised</c> as a JSON boolean in place of any <c>colonised</c> criterion. Null sends it
    /// false for a Guardian technology broker and leaves it out otherwise.
    /// </param>
    public static string Stations(StationQuery query, DateTimeOffset? now = null, bool? colonised = null)
    {
        colonised ??= query.TechnologyBroker == StationQuery.GuardianBroker ? false : null;

        var buffer = new ArrayBufferWriter<byte>();

        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = false }))
        {
            writer.WriteStartObject();
            writer.WriteStartObject("filters");

            WriteDistance(writer, query.Unbounded ? UnboundedMax : query.MaxDistance, query.MinDistance ?? 0);

            if (query.StationName is not null)
            {
                writer.WriteStartObject("name");
                writer.WriteString("value", query.StationName);
                writer.WriteEndObject();
            }

            if (query.StrongholdCarriers)
            {
                writer.WriteStartObject("name");
                writer.WriteStartArray("value");
                writer.WriteStringValue("Stronghold Carrier");
                writer.WriteEndArray();
                writer.WriteEndObject();

                writer.WriteStartObject("system_power_state");
                writer.WriteStartArray("value");
                writer.WriteStringValue("Stronghold");
                writer.WriteEndArray();
                writer.WriteEndObject();
            }

            if (query.Ship is not null)
            {
                writer.WriteStartObject("ships");
                writer.WriteStartArray("value");

                foreach (var name in OutfittingCatalogue.ShipNames(query.Ship))
                {
                    writer.WriteStringValue(name);
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            }

            if (query.Modules.Count == 1)
            {
                writer.WritePropertyName("modules");
                WriteModuleGroup(writer, query.Modules[0]);
            }
            else if (query.Modules.Count > 1)
            {
                writer.WriteStartArray("modules");

                foreach (var module in query.Modules)
                {
                    WriteModuleGroup(writer, module);
                }

                writer.WriteEndArray();
            }

            var economies = query.Modules.Select(module => module.Vehicle?.Economy).OfType<string>().Distinct().ToList();

            if (economies.Count > 0)
            {
                // Any share of the economy.
                writer.WriteStartObject("economies");

                foreach (var economy in economies)
                {
                    WriteGroupMember(writer, "name", economy);
                }

                writer.WriteEndObject();
            }

            if (query.IsAboutTraders)
            {
                // Two shapes in three lines, and they are not the same one — which is the whole lesson of
                // this file restated. `services` is a group whose member takes the value array;
                // `material_trader` is a plain choice, and the group spelling that works one line above
                // returns 2 stations where the flat one returns 565.
                writer.WriteStartObject("services");
                WriteGroupMember(writer, "name", "Material Trader");
                writer.WriteEndObject();
            }

            if (query.Services.Count > 0)
            {
                // One object per service, which matches stations with all of them; several names in one
                // object's value array matches stations with any.
                writer.WriteStartArray("services");

                foreach (var service in query.Services)
                {
                    writer.WriteStartObject();
                    WriteGroupMember(writer, "name", service);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
            }

            WriteChoice(writer, "material_trader", query.TraderType);
            WriteChoice(writer, "technology_broker", query.TechnologyBroker);

            if (colonised is { } inColony)
            {
                // A boolean, unlike the ["true"] the colonised criterion sends: any array means true.
                writer.WriteStartObject(ColonisedKey);
                writer.WriteBoolean("value", inColony);
                writer.WriteEndObject();
            }

            if (query.LargePadOnly || query.MinPad == PadSize.Large)
            {
                writer.WriteStartObject("has_large_pad");
                writer.WriteStartArray("value");
                writer.WriteStringValue("true");
                writer.WriteEndArray();
                writer.WriteEndObject();
            }
            else if (query.MinPad == PadSize.Medium)
            {
                WriteComparison(writer, "medium_pads", 1, UnboundedMax);
            }

            if (query.MaxStationDistance is { } furthest)
            {
                WriteComparison(writer, "distance_to_arrival", 0, furthest);
            }

            if (query.Kinds is not null || query.FixedOnly || !query.SurfaceStations)
            {
                WriteTypes(writer, AllStationTypes.Where(type =>
                    (query.Kinds is not { } kinds || kinds.Contains(SpanshStarSystemService.KindOf(type)))
                    && (query.SurfaceStations || !MarketSnapshot.IsSurfaceType(type))
                    && (!query.FixedOnly || StationQuery.IsFixedType(type))));
            }

            WriteCriteria(
                writer,
                GalaxySearchKind.Stations,
                colonised is null
                    ? query.Criteria
                    : [.. query.Criteria.Where(criterion => criterion.Filter.FieldOn(GalaxySearchKind.Stations) != ColonisedKey)]);

            if (query.Modules.Count > 0 || query.Ship is not null)
            {
                if (query.Modules.Count > 0)
                {
                    WriteReportAge(writer, "outfitting_updated_at", query.MaxReportAgeHours, now);
                }

                if (query.Ship is not null)
                {
                    WriteReportAge(writer, "shipyard_updated_at", query.MaxReportAgeHours, now);
                }
            }
            else
            {
                WriteReportAge(writer, "updated_at", query.MaxReportAgeHours, now);
            }

            writer.WriteEndObject();

            WriteSort(writer, query.Sort);

            writer.WriteNumber("size", query.Size);
            writer.WriteNumber("page", query.Page - 1);

            WriteReference(writer, query.ReferenceSystem, query.ReferencePosition);

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private const string ColonisedKey = "system_is_colonised";

    private static void WriteReference(Utf8JsonWriter writer, string? system, StarPosition? position)
    {
        if (position is { } point)
        {
            writer.WriteStartObject("reference_coords");
            writer.WriteNumber("x", point.X);
            writer.WriteNumber("y", point.Y);
            writer.WriteNumber("z", point.Z);
            writer.WriteEndObject();
        }
        else if (system is not null)
        {
            writer.WriteString("reference_system", system);
        }
    }

    /// <summary>The body search body.</summary>
    public static string Bodies(BodyQuery query)
    {
        var buffer = new ArrayBufferWriter<byte>();

        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = false }))
        {
            writer.WriteStartObject();
            writer.WriteStartObject("filters");

            if (!query.NoDistanceLimit)
            {
                WriteDistance(writer, query.MaxDistance);
            }

            WriteChoice(writer, "system_region", query.Region);

            if (query.SystemNames.Count > 0)
            {
                // A plain choice taking every name at once — three systems in one call returned exactly their
                // 65 bodies.
                writer.WriteStartObject("system_name");
                writer.WriteStartArray("value");

                foreach (var name in query.SystemNames)
                {
                    writer.WriteStringValue(name);
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            }

            WriteChoice(writer, "subtype", query.Subtype);
            WriteRingTypes(writer, query.RingTypes);
            WriteChoice(writer, "reserve_level", query.ReserveLevel);
            WriteChoices(writer, "luminosity_class", query.LuminosityClasses);

            if (query.Landable is true)
            {
                WriteChoice(writer, "is_landable", "true");
            }

            if (query.Terraformable is { } terraformable)
            {
                // Not a boolean of its own: the service models this as a state, and "not terraformable" is
                // one of its four values rather than the absence of the filter.
                WriteChoices(writer, "terraforming_state", terraformable ? TerraformableStates : [NotTerraformable]);
            }

            WriteSignals(writer, "signals", query.Signal, query.SignalCount);
            WriteSignals(writer, "ring_signals", query.RingSignal, query.RingSignalCount);

            if (query.Material is { } material)
            {
                // A group, like modules and signals — and only the name member exists.
                writer.WriteStartObject("materials");
                WriteGroupMember(writer, "name", material);
                writer.WriteEndObject();
            }

            WriteChoice(writer, "landmark_subtype", query.CodexEntry);
            WriteChoice(writer, "volcanism_type", query.Volcanism);
            WriteChoice(writer, "atmosphere", query.Atmosphere);
            WriteChoice(writer, "is_rotational_period_tidally_locked", query.TidallyLocked is true ? "true" : null);

            // The comparison shape: in the min/max shape none of these filtered correctly.
            WriteComparison(writer, "gravity", query.GravityMin, query.GravityMax);
            WriteComparison(writer, "surface_temperature", query.TemperatureMin, query.TemperatureMax);
            WriteComparison(writer, "distance_to_arrival", 0, query.MaxArrivalDistance);

            WriteCriteria(writer, GalaxySearchKind.Bodies, query.Criteria);

            writer.WriteEndObject();

            WriteSort(writer, query.Sort);

            writer.WriteNumber("size", query.Size);
            writer.WriteNumber("page", query.Page - 1);

            WriteReference(writer, query.ReferenceSystem, query.ReferencePosition);

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>The colonisation candidate scan: every system within claim range, least populated first.</summary>
    public static string Colonisation(ColonisationQuery query)
    {
        var buffer = new ArrayBufferWriter<byte>();

        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = false }))
        {
            writer.WriteStartObject();
            writer.WriteStartObject("filters");

            WriteDistance(writer, query.MaxDistance);

            writer.WriteEndObject();

            writer.WriteStartArray("sort");

            writer.WriteStartObject();
            writer.WriteStartObject("population");
            writer.WriteString("direction", "asc");
            writer.WriteEndObject();
            writer.WriteEndObject();

            writer.WriteStartObject();
            writer.WriteStartObject("distance");
            writer.WriteString("direction", "asc");
            writer.WriteEndObject();
            writer.WriteEndObject();

            writer.WriteEndArray();

            writer.WriteNumber("size", ColonisationQuery.ScanSize);
            writer.WriteNumber("page", 0);
            writer.WriteString("reference_system", query.ReferenceSystem);

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>
    /// The nearest systems with a faction in one of a mission type's states, or under one of its governments,
    /// within a distance. A presence filter matches any faction present, not only the controlling one.
    /// </summary>
    public static string MissionStations(MissionStationQuery query)
    {
        var buffer = new ArrayBufferWriter<byte>();

        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = false }))
        {
            writer.WriteStartObject();
            writer.WriteStartObject("filters");

            WriteDistance(writer, query.MaxDistance);

            if (query.FactionFilter.Count > 0)
            {
                writer.WriteStartArray("minor_faction_presences");
                writer.WriteStartObject();
                writer.WriteStartObject(query.FiltersOnStates ? "state" : "government");
                writer.WriteStartArray("value");

                foreach (var value in query.FactionFilter)
                {
                    writer.WriteStringValue(value);
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
                writer.WriteEndObject();
                writer.WriteEndArray();
            }

            writer.WriteEndObject();

            WriteFooter(writer, null, MissionStationQuery.ScanSize, 0, query.ReferenceSystem);

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>The largest page a systems search returns.</summary>
    public const int FactionPageSize = 500;

    /// <summary>
    /// One page, counted from 0, of the systems where a faction is present, sorted by name so that pages do
    /// not overlap. The name is matched exactly, case included.
    /// </summary>
    public static string Faction(string faction, int page)
    {
        var buffer = new ArrayBufferWriter<byte>();

        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = false }))
        {
            writer.WriteStartObject();
            writer.WriteStartObject("filters");
            writer.WriteStartArray("minor_faction_presences");
            writer.WriteStartObject();
            writer.WriteStartObject("name");
            writer.WriteStartArray("value");
            writer.WriteStringValue(faction);
            writer.WriteEndArray();
            writer.WriteEndObject();
            writer.WriteEndObject();
            writer.WriteEndArray();
            writer.WriteEndObject();

            writer.WriteStartArray("sort");
            writer.WriteStartObject();
            writer.WriteStartObject("name");
            writer.WriteString("direction", "asc");
            writer.WriteEndObject();
            writer.WriteEndObject();
            writer.WriteEndArray();

            writer.WriteNumber("size", FactionPageSize);
            writer.WriteNumber("page", page);

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>The systems with these id64 values, each with its bodies.</summary>
    public static string SystemsByAddress(IReadOnlyCollection<long> addresses)
    {
        var buffer = new ArrayBufferWriter<byte>();

        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = false }))
        {
            writer.WriteStartObject();
            writer.WriteStartObject("filters");
            writer.WriteStartObject("id64");
            writer.WriteStartArray("value");

            foreach (var address in addresses)
            {
                writer.WriteNumberValue(address);
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
            writer.WriteEndObject();
            writer.WriteNumber("size", addresses.Count);
            writer.WriteNumber("page", 0);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>The systems within a distance of a position, nearest first.</summary>
    public static string SystemsNear(StarPosition position, double lightYears, int size)
    {
        var buffer = new ArrayBufferWriter<byte>();

        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = false }))
        {
            writer.WriteStartObject();
            writer.WriteStartObject("filters");
            WriteDistance(writer, lightYears);
            writer.WriteEndObject();
            WriteSort(writer, null);
            writer.WriteNumber("size", size);
            writer.WriteNumber("page", 0);
            WriteReference(writer, null, position);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>One page of the systems in a sphere, nearest its centre first.</summary>
    public static string Sphere(SystemSphere sphere)
    {
        var buffer = new ArrayBufferWriter<byte>();

        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = false }))
        {
            writer.WriteStartObject();
            writer.WriteStartObject("filters");
            WriteDistance(writer, sphere.Radius);

            if (sphere.PopulatedOnly)
            {
                // The service ignores a population filter in the min/max shape.
                WriteComparison(writer, "population", 1, LargestPopulation);
            }

            writer.WriteEndObject();
            WriteSort(writer, null);
            writer.WriteNumber("size", SystemSphere.PageSize);
            writer.WriteNumber("page", sphere.Page - 1);
            WriteReference(writer, null, sphere.Centre);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private const double LargestPopulation = 100_000_000_000;

    /// <summary>The systems an Exploited, Fortified or Stronghold state covers within a distance, nearest first.</summary>
    public static string PowerplayNear(string referenceSystem, double lightYears)
    {
        var buffer = new ArrayBufferWriter<byte>();

        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = false }))
        {
            writer.WriteStartObject();
            writer.WriteStartObject("filters");

            WriteDistance(writer, lightYears);

            writer.WriteStartObject("power_state");
            writer.WriteStartArray("value");
            writer.WriteStringValue("Exploited");
            writer.WriteStringValue("Fortified");
            writer.WriteStringValue("Stronghold");
            writer.WriteEndArray();
            writer.WriteEndObject();

            writer.WriteEndObject();

            WriteFooter(writer, null, PowerplayNeighbourhood.Limit, 0, referenceSystem);

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>The systems a Power controls, updated since a time, most undermined first, at most <see cref="PowerplayNeighbourhood.Limit"/>.</summary>
    public static string ControlledBy(string power, DateTimeOffset since)
    {
        var buffer = new ArrayBufferWriter<byte>();

        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = false }))
        {
            writer.WriteStartObject();
            writer.WriteStartObject("filters");
            WriteValueFilter(writer, "controlling_power", power);
            WriteReportSince(writer, "updated_at", since);
            writer.WriteEndObject();

            writer.WriteStartArray("sort");
            writer.WriteStartObject();
            writer.WriteStartObject("power_state_undermining");
            writer.WriteString("direction", "desc");
            writer.WriteEndObject();
            writer.WriteEndObject();
            writer.WriteEndArray();

            writer.WriteNumber("size", PowerplayNeighbourhood.Limit);
            writer.WriteNumber("page", 0);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>The unoccupied systems a Power is acquiring within a distance of a system, updated since a time, nearest first.</summary>
    public static string AcquiredNear(string power, string referenceSystem, double lightYears, DateTimeOffset since)
    {
        var buffer = new ArrayBufferWriter<byte>();

        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = false }))
        {
            writer.WriteStartObject();
            writer.WriteStartObject("filters");
            WriteDistance(writer, lightYears);
            WriteValueFilter(writer, "power_state", "Unoccupied");
            WriteValueFilter(writer, "power", power);
            WriteReportSince(writer, "updated_at", since);
            writer.WriteEndObject();

            WriteFooter(writer, null, PowerplayNeighbourhood.Limit, 0, referenceSystem);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>The systems the Powers other than one control within a distance of a system, updated since a time, nearest first.</summary>
    public static string RivalsNear(string power, string referenceSystem, double lightYears, DateTimeOffset since)
    {
        var buffer = new ArrayBufferWriter<byte>();

        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = false }))
        {
            writer.WriteStartObject();
            writer.WriteStartObject("filters");
            WriteDistance(writer, lightYears);

            writer.WriteStartObject("controlling_power");
            writer.WriteStartArray("value");

            foreach (var other in PowerplayRanks.Powers.Where(other => !string.Equals(other, power, StringComparison.OrdinalIgnoreCase)))
            {
                writer.WriteStringValue(other);
            }

            writer.WriteEndArray();
            writer.WriteEndObject();

            writer.WriteStartObject("power_state");
            writer.WriteStartArray("value");
            writer.WriteStringValue("Exploited");
            writer.WriteStringValue("Fortified");
            writer.WriteStringValue("Stronghold");
            writer.WriteEndArray();
            writer.WriteEndObject();

            WriteReportSince(writer, "updated_at", since);

            writer.WriteEndObject();

            WriteFooter(writer, null, PowerplayNeighbourhood.Limit, 0, referenceSystem);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private static void WriteValueFilter(Utf8JsonWriter writer, string field, string value)
    {
        writer.WriteStartObject(field);
        writer.WriteStartArray("value");
        writer.WriteStringValue(value);
        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void WriteDistance(Utf8JsonWriter writer, double max, double min = 0)
    {
        writer.WriteStartObject("distance");
        writer.WriteString("min", Number(min));
        writer.WriteString("max", Number(max));
        writer.WriteEndObject();
    }

    private static void WriteFooter(Utf8JsonWriter writer, SearchSort? sort, int size, int page, string referenceSystem)
    {
        WriteSort(writer, sort);

        writer.WriteNumber("size", size);
        writer.WriteNumber("page", page);
        writer.WriteString("reference_system", referenceSystem);
    }

    /// <summary>The sort array: <paramref name="sort"/>, or nearest first when it is null.</summary>
    private static void WriteSort(Utf8JsonWriter writer, SearchSort? sort)
    {
        var (field, direction) = SearchSorts.Wire(sort);

        writer.WriteStartArray("sort");
        writer.WriteStartObject();
        writer.WriteStartObject(field);
        writer.WriteString("direction", direction);
        writer.WriteEndObject();
        writer.WriteEndObject();
        writer.WriteEndArray();
    }

    /// <summary>One type as a <c>type</c> member; several as a list of them, which requires every one.</summary>
    private static void WriteRingTypes(Utf8JsonWriter writer, IReadOnlyList<string> types)
    {
        if (types.Count == 1)
        {
            writer.WriteStartObject("rings");
            writer.WriteString("type", types[0]);
            writer.WriteEndObject();
        }
        else if (types.Count > 1)
        {
            writer.WriteStartArray("rings");

            foreach (var type in types)
            {
                writer.WriteStartObject();
                writer.WriteString("type", type);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }
    }

    /// <summary>A choice of any of <paramref name="values"/>; nothing when there are none.</summary>
    private static void WriteChoices(Utf8JsonWriter writer, string name, IReadOnlyList<string> values)
    {
        if (values.Count == 0)
        {
            return;
        }

        writer.WriteStartObject(name);
        writer.WriteStartArray("value");

        foreach (var value in values)
        {
            writer.WriteStringValue(value);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void WriteChoice(Utf8JsonWriter writer, string name, string? value)
    {
        if (value is null)
        {
            return;
        }

        writer.WriteStartObject(name);
        writer.WriteStartArray("value");
        writer.WriteStringValue(value);
        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    /// <summary>A comparison filter from 0 or <paramref name="min"/>, unbounded above unless <paramref name="max"/> is set; nothing when neither narrows.</summary>
    private static void WriteComparison(Utf8JsonWriter writer, string name, double? min, double? max)
    {
        if (max is null && (min is null || min == 0))
        {
            return;
        }

        writer.WriteStartObject(name);
        writer.WriteStartArray("value");
        writer.WriteStringValue(Number(min ?? 0));
        writer.WriteStringValue(Number(max ?? UnboundedMax));
        writer.WriteEndArray();
        writer.WriteString("comparison", "<=>");
        writer.WriteEndObject();
    }

    /// <summary>The market sweep behind d47's own trade planner (Phase 36).</summary>
    /// <param name="commodity">
    /// Narrows the search to stations that actually stock — or want — this, server-side (#156).
    /// </param>
    /// <param name="selling">
    /// Which side the bound goes on: supply for a Commander buying, demand for one selling.
    /// </param>
    /// <param name="includeCarriers">
    /// Fleet carriers, excluded server-side unless asked for (#308).
    /// </param>
    /// <param name="surfaceStations">
    /// Also planetary ports, outposts and settlements (#308).
    /// </param>
    /// <param name="maxStationDistance">
    /// Light seconds from the star, filtered server-side on <c>distance_to_arrival</c> as a
    /// <c>value</c> pair with <c>comparison</c> <c>&lt;=&gt;</c>. A min/max object is ignored by the
    /// index: on 2026-10-03, 20 ly around Sol returned 3,601 stations unfiltered and 3,596 with
    /// 0–1,000 Ls, against 2,394 with the comparison shape (#808).
    /// </param>
    /// <param name="largePad">
    /// Forwarded the same way <see cref="Stations"/> already does (#308).
    /// </param>
    public static string Markets(
        string referenceSystem,
        double radius,
        int size,
        int page,
        string? commodity = null,
        bool selling = false,
        int minimum = 1,
        bool includeCarriers = false,
        bool surfaceStations = false,
        double? maxStationDistance = null,
        bool largePad = false)
    {
        var buffer = new ArrayBufferWriter<byte>();

        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = false }))
        {
            writer.WriteStartObject();
            writer.WriteStartObject("filters");

            WriteDistance(writer, radius);

            if (!includeCarriers || !surfaceStations)
            {
                WriteStationTypeFilter(writer, includeCarriers, surfaceStations);
            }

            if (maxStationDistance is { } furthest)
            {
                WriteComparison(writer, "distance_to_arrival", 0, furthest);
            }

            WriteChoice(writer, "has_large_pad", largePad ? "true" : null);

            if (commodity is { Length: > 0 } wanted)
            {
                WriteMarketFilter(writer, wanted, selling, minimum);
            }

            writer.WriteEndObject();

            WriteFooter(writer, null, size, page, referenceSystem);

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>How many Stronghold Carriers one Power's list asks for; on 2026-11-10 the most any Power had was 91.</summary>
    public const int StrongholdCarrierListSize = 500;

    /// <summary>Every Stronghold Carrier in a system <paramref name="power"/> holds as a Stronghold, wherever it is.</summary>
    public static string StrongholdCarriers(string power)
    {
        var buffer = new ArrayBufferWriter<byte>();

        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = false }))
        {
            writer.WriteStartObject();
            writer.WriteStartObject("filters");

            writer.WriteStartObject("name");
            writer.WriteStartArray("value");
            writer.WriteStringValue(StrongholdCarrier.Name);
            writer.WriteEndArray();
            writer.WriteEndObject();

            writer.WriteStartObject("system_power_state");
            writer.WriteStartArray("value");
            writer.WriteStringValue(StrongholdCarrier.PowerState);
            writer.WriteEndArray();
            writer.WriteEndObject();

            writer.WriteStartObject("system_controlling_power");
            writer.WriteStartArray("value");
            writer.WriteStringValue(power);
            writer.WriteEndArray();
            writer.WriteEndObject();

            writer.WriteEndObject();

            writer.WriteNumber("size", StrongholdCarrierListSize);
            writer.WriteNumber("page", 0);

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>The terraforming states of a terraformable body: a candidate, in progress or done.</summary>
    private static readonly string[] TerraformableStates = ["Terraformable", "Terraforming", "Terraformed"];

    private const string NotTerraformable = "Not terraformable";

    /// <summary>
    /// Every station type the live index reports, confirmed against
    /// <c>/api/stations/field_values/type</c> on 2026-09-06.
    /// </summary>
    private static readonly string[] AllStationTypes =
    [
        "Asteroid base", "Coriolis Starport", "Dodec Starport", "Drake-Class Carrier", "Mega ship",
        "Ocellus Starport", "Orbis Starport", "Outpost", "Planetary Construction Depot",
        "Planetary Outpost", "Planetary Port", "Settlement", "Space Construction Depot",
        "Surface Settlement",
    ];

    /// <summary>
    /// Excludes carriers and/or surface stations server-side by naming every type that is neither,
    /// rather than by naming what to drop — <c>type</c> is a group filter like <c>modules</c> and
    /// <c>signals</c>, which this file has repeatedly measured as an inclusion list rather than a
    /// comparison (#308).
    /// </summary>
    private static void WriteStationTypeFilter(Utf8JsonWriter writer, bool includeCarriers, bool surfaceStations)
    {
        WriteTypes(writer, AllStationTypes.Where(type =>
            (includeCarriers || !MarketSnapshot.IsCarrierType(type))
            && (surfaceStations || !MarketSnapshot.IsSurfaceType(type))));
    }

    private static void WriteTypes(Utf8JsonWriter writer, IEnumerable<string> types)
    {
        writer.WriteStartObject("type");
        writer.WriteStartArray("value");

        foreach (var type in types)
        {
            writer.WriteStringValue(type);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    /// <summary>A numeric span in the <c>{"value":[min,max],"comparison":"&lt;=&gt;"}</c> shape.</summary>
    private static void WriteComparison(Utf8JsonWriter writer, string name, double min, double max)
    {
        writer.WriteStartObject(name);
        writer.WriteStartArray("value");
        writer.WriteStringValue(Number(min));
        writer.WriteStringValue(Number(max));
        writer.WriteEndArray();
        writer.WriteString("comparison", "<=>");
        writer.WriteEndObject();
    }

    /// <summary>Writes nothing without an age; otherwise a date range from the cutoff to a far-future date.</summary>
    private static void WriteReportAge(Utf8JsonWriter writer, string name, int? hours, DateTimeOffset? now)
    {
        if (hours is not { } age)
        {
            return;
        }

        WriteReportSince(writer, name, (now ?? DateTimeOffset.UtcNow).AddHours(-age));
    }

    /// <summary>Writes a date range from a time to a far-future date.</summary>
    private static void WriteReportSince(Utf8JsonWriter writer, string name, DateTimeOffset since)
    {
        var cutoff = since.UtcDateTime;

        writer.WriteStartObject(name);
        writer.WriteStartArray("value");
        writer.WriteStringValue(cutoff.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture));
        writer.WriteStringValue(FarFuture);
        writer.WriteEndArray();
        writer.WriteString("comparison", "<=>");
        writer.WriteEndObject();
    }

    private const string FarFuture = "2999-12-31T00:00:00";

    /// <summary>The commodity filter, always with a bound on it (#156).</summary>
    private static void WriteMarketFilter(Utf8JsonWriter writer, string commodity, bool selling, int minimum)
    {
        writer.WriteStartArray("market");
        writer.WriteStartObject();
        writer.WriteString("name", commodity);

        // The floor is the Commander's when they set one (#296), and 1 — "has any" — when they did not.
        writer.WriteStartObject(selling ? "demand" : "supply");
        writer.WriteStartArray("value");
        writer.WriteStringValue(Math.Max(1, minimum).ToString(CultureInfo.InvariantCulture));
        writer.WriteStringValue("1000000000");
        writer.WriteEndArray();
        writer.WriteString("comparison", "<=>");
        writer.WriteEndObject();

        writer.WriteEndObject();
        writer.WriteEndArray();
    }

    private static void WriteSignals(Utf8JsonWriter writer, string group, string? name, int? count)
    {
        if (name is null)
        {
            return;
        }

        writer.WriteStartObject(group);
        WriteGroupMember(writer, "name", name);

        if (count is not null)
        {
            // A number, not a range object.
            writer.WriteNumber("count", count.Value);
        }

        writer.WriteEndObject();
    }

    private static void WriteModuleGroup(Utf8JsonWriter writer, ModuleRequirement module)
    {
        writer.WriteStartObject();

        writer.WriteStartObject("name");
        writer.WriteStartArray("value");

        foreach (var name in OutfittingCatalogue.ModuleNames(module.Name))
        {
            writer.WriteStringValue(name);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();

        if (module.Class is not null)
        {
            WriteGroupMember(writer, "class", module.Class);
        }

        if (module.Rating is not null)
        {
            WriteGroupMember(writer, "rating", module.Rating);
        }

        writer.WriteEndObject();
    }

    private static void WriteGroupMember(Utf8JsonWriter writer, string name, string value)
    {
        writer.WriteStartObject(name);
        writer.WriteStartArray("value");
        writer.WriteStringValue(value);
        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    /// <summary>Stands in for "no upper bound".</summary>
    private const double UnboundedMax = 1_000_000_000_000;

    private static string Number(double value) =>
        value == Math.Floor(value) && Math.Abs(value) < 1e15
            ? ((long)value).ToString(CultureInfo.InvariantCulture)
            : value.ToString("0.####", CultureInfo.InvariantCulture);
}
