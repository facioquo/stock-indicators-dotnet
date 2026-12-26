using System.Globalization;
using System.Reflection;
using System.Text.Json;

namespace Catalogging;

/// <summary>
/// Catalog binding tests asserting that every listing names members that exist:
/// - <c>MethodName</c> resolves to a public static indicator method
/// - each <c>Results[].DataName</c> resolves to a property on the result record
/// - each <c>Parameters[].ParameterName</c> resolves to a method parameter, in order
/// - each <c>Parameters[].IsRequired</c> agrees with whether C# lets a caller omit it
///   and still get the behavior the listing describes
/// - each parameter the method takes as an enum lists that enum's values in <c>EnumOptions</c>
/// </summary>
/// <remarks>
/// These names are plain strings in the <c>*.Catalog.cs</c> definitions, so the
/// compiler cannot catch a rename or removal on the library side. Catalog-driven
/// consumers — codegen, chart binding, tool wrappers — bind by these names, and a
/// stale one either advertises a field that is never populated or, for a parameter,
/// silently supplies the default instead of the requested value. Every listing is
/// checked so drift fails here rather than downstream.
/// </remarks>
[TestClass]
public class CatalogBindingTests : TestBase
{
    [TestMethod]
    public void EveryListingBindsToAnIndicatorMethod()
    {
        List<string> violations = [];

        foreach (IndicatorListing listing in Catalog.Get())
        {
            string identity = CatalogReflection.Describe(listing);

            if (string.IsNullOrWhiteSpace(listing.MethodName))
            {
                violations.Add($"{identity}: MethodName is not set");
                continue;
            }

            IReadOnlyList<MethodInfo> overloads
                = CatalogReflection.GetOverloads(listing);

            if (overloads.Count == 0)
            {
                violations.Add($"{identity}: method '{listing.MethodName}' does not exist");
                continue;
            }

            if (overloads.Any(static m => CatalogReflection.GetResultType(m) is null))
            {
                violations.Add(
                    $"{identity}: result record type of '{listing.MethodName}' cannot be resolved");
            }
        }

        string.Join(Environment.NewLine, violations).Should().BeEmpty(
            "every catalog listing must name an indicator method that exists and returns a resolvable result record");
    }

    [TestMethod]
    public void EveryListingDeclaresTheClassHoldingAllItsOverloads()
    {
        List<string> violations = [];

        foreach (IndicatorListing listing in Catalog.Get())
        {
            if (string.IsNullOrWhiteSpace(listing.MethodName))
            {
                continue;
            }

            // every style's overloads, since an IndyMath operator names a Series and a stream hub method
            IEnumerable<MethodInfo> declared = CatalogMethodResolver.GetOverloads(listing.MethodName);
            IEnumerable<MethodInfo> everywhere = CatalogReflection.GetAssemblyOverloads(listing.MethodName);

            if (!declared.ToHashSet().SetEquals(everywhere))
            {
                violations.Add(
                    $"{CatalogReflection.Describe(listing)}: '{listing.MethodName}' is also declared "
                  + "outside the class its listing names");
            }
        }

        string.Join(Environment.NewLine, violations).Should().BeEmpty(
            "a listing resolves its method only on its declaring type, so that type must hold every overload");
    }

    [TestMethod]
    public void RegisteringOneMethodNameFromTwoClassesThrows()
    {
        CatalogMethodResolver.Register(typeof(FirstDeclarer), nameof(FirstDeclarer.ToDuplicateName));

        Action second = static () => CatalogMethodResolver.Register(typeof(SecondDeclarer), nameof(SecondDeclarer.ToDuplicateName));

        second.Should().Throw<InvalidOperationException>()
            .WithMessage("*ToDuplicateName*FirstDeclarer*SecondDeclarer*");
    }

    [TestMethod]
    public void CopiedListingResolvesTheMethodItNames()
    {
        IndicatorListing? ema = Catalog.Get("EMA", Style.Series);
        IndicatorListing? sma = Catalog.Get("SMA", Style.Series);
        ema.Should().NotBeNull();
        sma.Should().NotBeNull();

        IndicatorListing copy = ema with { MethodName = sma.MethodName };

        CatalogReflection.GetOverloads(copy)
            .Should().NotBeEmpty()
            .And.BeEquivalentTo(CatalogReflection.GetOverloads(sma));

        copy.Execute<SmaResult>(Bars)
            .Should().BeEquivalentTo(Bars.ToSma(20));

        // derived when the catalog builds a listing, so a copy keeps the original's
        copy.ResultRecordType.Should().Be(ema.ResultRecordType);
    }

    [TestMethod]
    public void MethodNoListingNamesDoesNotResolve()
    {
        // a library static method outside the catalog, such as a utility, is not an
        // indicator method a listing can execute
        IndicatorListing? ema = Catalog.Get("EMA", Style.Series);
        ema.Should().NotBeNull();

        IndicatorListing listing = ema with { MethodName = "ToSortedList" };

        CatalogReflection.GetOverloads(listing).Should().BeEmpty();
    }

    [TestMethod]
    public void EveryResultDataNameExistsOnResultRecord()
    {
        List<string> violations = [];

        foreach (IndicatorListing listing in Catalog.Get())
        {
            string identity = CatalogReflection.Describe(listing);

            IReadOnlyList<MethodInfo> overloads
                = CatalogReflection.GetOverloads(listing);

            List<Type> resultTypes = overloads
                .Select(CatalogReflection.GetResultType)
                .OfType<Type>()
                .Distinct()
                .ToList();

            if (resultTypes.Count == 0)
            {
                continue; // reported by EveryListingBindsToAnIndicatorMethod
            }

            foreach (Type resultType in resultTypes)
            {
                ISet<string> properties = CatalogReflection.GetPropertyNames(resultType);

                foreach (IndicatorResult result in listing.Results)
                {
                    if (!properties.Contains(result.DataName))
                    {
                        violations.Add(
                            $"{identity}: DataName '{result.DataName}' is not a property on {resultType.Name} "
                          + $"(has: {string.Join(", ", properties.Order(StringComparer.Ordinal))})");
                    }
                }
            }
        }

        string.Join(Environment.NewLine, violations).Should().BeEmpty(
            "every catalog result must name a property that exists on the indicator's result record");
    }

    [TestMethod]
    public void EveryParameterNameMatchesMethodSignature()
    {
        List<string> violations = [];

        foreach (IndicatorListing listing in Catalog.Get())
        {
            if (listing.Parameters is null or { Count: 0 })
            {
                continue;
            }

            string identity = CatalogReflection.Describe(listing);

            IReadOnlyList<MethodInfo> overloads
                = CatalogReflection.GetOverloads(listing);

            if (overloads.Count == 0)
            {
                continue; // reported by EveryListingBindsToAnIndicatorMethod
            }

            string[] catalogNames = listing.Parameters
                .Select(static p => p.ParameterName)
                .ToArray();

            bool bound = overloads.Any(m => CatalogReflection.IsContiguousRun(
                catalogNames,
                CatalogReflection.GetParameterNames(m)));

            if (!bound)
            {
                IEnumerable<string> signatures = overloads.Select(static m
                    => $"({string.Join(", ", m.GetParameters().Select(static p => p.Name))})");

                violations.Add(
                    $"{identity}: parameters [{string.Join(", ", catalogNames)}] are not a contiguous, "
                  + $"in-order run in any overload of '{listing.MethodName}' {string.Join(" | ", signatures)}");
            }
        }

        string.Join(Environment.NewLine, violations).Should().BeEmpty(
            "every catalog parameter must name a method parameter, in the contiguous order the executor binds them positionally");
    }

    [TestMethod]
    public void EveryParameterIsRequiredMatchesCallability()
    {
        List<string> violations = [];

        foreach (IndicatorListing listing in Catalog.Get())
        {
            if (listing.Parameters is null or { Count: 0 })
            {
                continue;
            }

            IReadOnlyList<MethodInfo> overloads
                = CatalogReflection.GetOverloads(listing);

            string[] catalogNames = listing.Parameters
                .Select(static p => p.ParameterName)
                .ToArray();

            bool aligned = overloads.Any(m => CatalogReflection.IsContiguousRun(
                catalogNames,
                CatalogReflection.GetParameterNames(m)));

            if (!aligned)
            {
                continue; // reported by EveryParameterNameMatchesMethodSignature
            }

            string identity = CatalogReflection.Describe(listing);

            for (int i = 0; i < listing.Parameters.Count; i++)
            {
                IndicatorParam param = listing.Parameters[i];

                bool defaulted = CatalogReflection.TryGetCSharpDefault(
                    overloads, catalogNames, i, out object? csharpDefault);

                bool shorter = CatalogReflection.HasShorterOverload(overloads, catalogNames, i);

                // no form of the method leaves it out, so a caller must supply it
                if (!defaulted && !shorter && !param.IsRequired)
                {
                    violations.Add(
                        $"{identity}: '{param.ParameterName}' is marked optional, but every form of "
                      + $"'{listing.MethodName}' requires it");
                }

                // C# already supplies a value, so demanding one over-constrains callers
                if (defaulted && param.IsRequired)
                {
                    violations.Add(
                        $"{identity}: '{param.ParameterName}' is marked required, but "
                      + $"'{listing.MethodName}' gives it a default");
                }

                // optional plus a declared default promises that omitting yields that
                // default; no C# default backs the promise here, so only running both
                // forms shows whether the shorter overload keeps it
                if (!param.IsRequired && param.DefaultValue is not null && !defaulted && shorter
                 && OmittingDiffersFromDefault(listing, i) is string difference)
                {
                    violations.Add(
                        $"{identity}: '{param.ParameterName}' is marked optional with default "
                      + $"'{param.DefaultValue}', but omitting it selects a shorter overload of "
                      + $"'{listing.MethodName}' that {difference}");
                }

                // an advertised default that differs from the one C# applies is the
                // silent-wrong-value case: the caller omits the argument expecting the
                // documented number and the method uses another
                if (defaulted
                 && param.DefaultValue is not null
                 && !CatalogReflection.DefaultsAgree(csharpDefault, param.DefaultValue))
                {
                    violations.Add(
                        $"{identity}: '{param.ParameterName}' advertises default "
                      + $"'{param.DefaultValue}', but '{listing.MethodName}' applies "
                      + $"'{csharpDefault}' when the argument is omitted");
                }
            }
        }

        string.Join(Environment.NewLine, violations).Should().BeEmpty(
            "IsRequired must track whether C# lets a caller omit the argument and still get what "
          + "the listing describes; catalog-driven code generation reads it to decide whether to "
          + "emit one, so an understated value produces source that does not compile and a default "
          + "the shorter overload ignores produces a silently different indicator");
    }

    // runs the listing with the parameter at index and every one after it left out,
    // then with their declared defaults; null when the two give the same results
    private static string? OmittingDiffersFromDefault(IndicatorListing listing, int index)
    {
        try
        {
            string omitted = Serialize(Prepare(listing, (listing.Parameters ?? []).Skip(index)));
            string withDefault = Serialize(Prepare(listing, []));

            return omitted == withDefault ? null : "does not apply that value";
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or TargetInvocationException)
        {
            return $"cannot be compared with it: {ex.Message}";
        }
    }

    // bars fill the first series parameter, so a second one takes other data
    private static ListingExecutionBuilder Prepare(
        IndicatorListing listing, IEnumerable<IndicatorParam> omitted)
    {
        ListingExecutionBuilder builder = new(listing);

        foreach (IndicatorParam series in (listing.Parameters ?? [])
            .Where(static p => p.DataType == IndicatorParam.SeriesDataType)
            .Skip(1))
        {
            builder = builder.WithParamValue(series.ParameterName, OtherBars);
        }

        foreach (IndicatorParam param in omitted)
        {
            builder = builder.WithoutParam(param.ParameterName);
        }

        return builder.FromSource((IEnumerable<IBar>)Bars);
    }

    private static string Serialize(ListingExecutionBuilder builder)
        => JsonSerializer.Serialize(builder.Execute<object>());

    [TestMethod]
    public void EveryEnumParameterListsItsValues()
    {
        List<string> violations = [];
        int enumParameters = 0;

        foreach (IndicatorListing listing in Catalog.Get())
        {
            if (listing.Parameters is null or { Count: 0 })
            {
                continue;
            }

            string[] catalogNames = listing.Parameters
                .Select(static p => p.ParameterName)
                .ToArray();

            MethodInfo? method = CatalogReflection.GetOverloads(listing)
                .FirstOrDefault(m => CatalogReflection.IsContiguousRun(
                    catalogNames, CatalogReflection.GetParameterNames(m)));

            if (method is null)
            {
                continue; // reported by EveryParameterNameMatchesMethodSignature
            }

            string identity = CatalogReflection.Describe(listing);
            int offset = CatalogReflection.IndexOfRun(
                catalogNames, CatalogReflection.GetParameterNames(method));

            for (int i = 0; i < listing.Parameters.Count; i++)
            {
                IndicatorParam param = listing.Parameters[i];
                Type clrType = method.GetParameters()[offset + i].ParameterType;
                Type enumType = Nullable.GetUnderlyingType(clrType) ?? clrType;

                if (!enumType.IsEnum)
                {
                    if (param.DataType == "enum" || param.EnumOptions is not null)
                    {
                        violations.Add(
                            $"{identity}: '{param.ParameterName}' is catalogued as an enum, "
                          + $"but '{listing.MethodName}' takes {clrType.Name}");
                    }

                    continue;
                }

                enumParameters++;

                Dictionary<int, string> expected = Enum.GetValues(enumType)
                    .Cast<object>()
                    .ToDictionary(
                        static v => Convert.ToInt32(v, CultureInfo.InvariantCulture),
                        static v => $"{v}");

                if (listing.Uiid == "VWMA" && param.ParameterName == "candlePart")
                {
                    expected.Remove((int)CandlePart.Volume);
                }

                if (param.DataType != "enum"
                 || param.EnumOptions?.OrderBy(static kv => kv.Key)
                        .SequenceEqual(expected.OrderBy(static kv => kv.Key)) != true)
                {
                    violations.Add(
                        $"{identity}: '{param.ParameterName}' takes {enumType.Name}, but is catalogued "
                      + $"as '{param.DataType}' with options "
                      + $"[{string.Join(", ", (param.EnumOptions ?? []).Select(static kv => $"{kv.Key}={kv.Value}"))}]");
                }
            }
        }

        enumParameters.Should().BePositive("the catalog lists indicators that take enum parameters");

        string.Join(Environment.NewLine, violations).Should().BeEmpty(
            "a parameter whose method takes an enum must be catalogued through AddEnumParameter, "
          + "so EnumOptions names every value the method accepts; without it a catalog-driven "
          + "consumer can only offer an unvalidated number");
    }

    [TestMethod]
    public void EveryListingBindsToMethodOfItsOwnStyle()
    {
        List<string> violations = [];

        foreach (IndicatorListing listing in Catalog.Get())
        {
            IReadOnlyList<MethodInfo> overloads
                = CatalogReflection.GetOverloads(listing);

            if (overloads.Count == 0)
            {
                continue; // reported by EveryListingBindsToAnIndicatorMethod
            }

            if (!overloads.Any(m => CatalogReflection.GetImpliedStyle(m) == listing.Style))
            {
                IEnumerable<string> shapes = overloads
                    .Select(static m => CatalogReflection.GetImpliedStyle(m)?.ToString() ?? "unrecognized")
                    .Distinct(StringComparer.Ordinal);

                violations.Add(
                    $"{CatalogReflection.Describe(listing)}: '{listing.MethodName}' returns "
                  + $"{string.Join(" or ", shapes)} shape, not {listing.Style}");
            }
        }

        string.Join(Environment.NewLine, violations).Should().BeEmpty(
            "a listing must bind to a method of its own style; all three styles share a result record, so the record alone cannot reveal a cross-style mistake");
    }

    private static class FirstDeclarer
    {
        public static int ToDuplicateName() => 1;
    }

    private static class SecondDeclarer
    {
        public static int ToDuplicateName() => 2;
    }
}
