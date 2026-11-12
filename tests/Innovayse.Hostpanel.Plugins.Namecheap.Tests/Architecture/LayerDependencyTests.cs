using System.Reflection;
using System.Reflection.Emit;
using Innovayse.Hostpanel.Plugins.Namecheap.Application;
using Innovayse.Hostpanel.Plugins.Namecheap.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Architecture;

/// <summary>
/// The plugin layers point inward only: Infrastructure may use Application and Domain, Application may use Domain, and
/// Domain uses neither. The scan reads the signatures of every type (base types, interfaces, fields, properties, method
/// and constructor parameters and returns) and the instructions of every method body (calls, object creations, field
/// accesses, type tokens), so a type used only inside a method is seen too. What it does not see: a type reached only
/// through a member of a type from another assembly, and a type named only in a string.
/// </summary>
public sealed class LayerDependencyTests
{
    /// <summary>The root namespace of the plugin, the parent of the three layer namespaces.</summary>
    private const string Root = "Innovayse.Hostpanel.Plugins.Namecheap";

    /// <summary>The first byte of every two byte IL instruction.</summary>
    private const byte TwoByteOpCodePrefix = 0xFE;

    /// <summary>Every member, whatever its visibility, declared by the type itself.</summary>
    private const BindingFlags AllMembers =
        BindingFlags.Public
        | BindingFlags.NonPublic
        | BindingFlags.Instance
        | BindingFlags.Static
        | BindingFlags.DeclaredOnly;

    /// <summary>The IL instructions by their value, to read a method body.</summary>
    private static readonly Dictionary<short, OpCode> OpCodesByValue = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(field => field.FieldType == typeof(OpCode))
        .Select(field => (OpCode)field.GetValue(null)!)
        .ToDictionary(opcode => opcode.Value);

    /// <summary>The plugin assembly under inspection.</summary>
    private static readonly Assembly Plugin = typeof(NamecheapRegistrarPlugin).Assembly;

    /// <summary>
    /// The plugin entry point named in <c>plugin.json</c>; the one Application type that composes Infrastructure.
    /// </summary>
    private static readonly Type EntryPoint = typeof(NamecheapRegistrarPlugin);

    /// <summary>Gets the layer folder names.</summary>
    private static string[] LayerNames => ["Domain", "Application", "Infrastructure"];

    /// <summary>Domain holds the pure Namecheap rules and references neither Application nor Infrastructure.</summary>
    [Fact]
    public void Domain_ReferencesNeitherApplicationNorInfrastructure()
    {
        var offenders = Violations("Domain", ["Application", "Infrastructure"], entryPointExempt: false);

        offenders.Should().BeEmpty("Domain is the innermost layer");
    }

    /// <summary>
    /// Application depends on Domain and its own ports; only the entry point may name an Infrastructure type, to
    /// compose it.
    /// </summary>
    [Fact]
    public void Application_ReferencesNoInfrastructure_ExceptInTheEntryPoint()
    {
        var offenders = Violations("Application", ["Infrastructure"], entryPointExempt: true);

        offenders.Should().BeEmpty(
            "Application reaches the outside only through ports, and the entry point composes the adapter");
    }

    /// <summary>
    /// The scan sees real references: the Infrastructure client names the Application port it implements.
    /// </summary>
    [Fact]
    public void Scan_SeesTheClientsReferenceToItsPort()
    {
        var referenced = Referenced(typeof(NamecheapApiClient));

        referenced.Should().Contain(typeof(INamecheapApi));
    }

    /// <summary>
    /// The scan sees a type used only inside a method body: the entry point builds the client in its constructor and
    /// keeps no field, parameter or return of that type.
    /// </summary>
    [Fact]
    public void Scan_SeesATypeUsedOnlyInsideAMethodBody()
    {
        var referenced = Referenced(EntryPoint);

        referenced.Should().Contain(typeof(NamecheapApiClient));
    }

    /// <summary>
    /// Every plugin type lives in one of the three layer namespaces, so the rules above cover all the code.
    /// </summary>
    [Fact]
    public void EveryType_LivesInALayer()
    {
        var strays = Plugin.GetTypes()
            .Where(type => type.DeclaringType is null && !IsCompilerGenerated(type))
            .Where(type => !LayerNames.Any(layer => InLayer(type, layer)))
            .Select(type => type.FullName);

        strays.Should().BeEmpty();
    }

    /// <summary>Finds the types of a layer that reference a forbidden layer.</summary>
    /// <param name="layer">The layer to scan.</param>
    /// <param name="forbidden">The layers it must not reference.</param>
    /// <param name="entryPointExempt">Whether the plugin entry point, and the types nested in it, are skipped.</param>
    /// <returns>One line per offending type and the type it references.</returns>
    private static List<string> Violations(string layer, string[] forbidden, bool entryPointExempt)
    {
        var offenders = new List<string>();
        foreach (var type in Plugin.GetTypes().Where(type => InLayer(type, layer)))
        {
            if (entryPointExempt && Outermost(type) == EntryPoint)
            {
                continue;
            }

            foreach (var referenced in Referenced(type))
            {
                if (forbidden.Any(other => InLayer(referenced, other)))
                {
                    offenders.Add($"{type.FullName} -> {referenced.FullName}");
                }
            }
        }

        return offenders;
    }

    /// <summary>Tells whether a type is declared in a layer's namespace or one below it.</summary>
    /// <param name="type">The type.</param>
    /// <param name="layer">The layer folder name.</param>
    /// <returns>True when the type's namespace is the layer's or a child of it.</returns>
    private static bool InLayer(Type type, string layer)
    {
        var ns = type.Namespace ?? string.Empty;
        var prefix = $"{Root}.{layer}";
        return ns == prefix || ns.StartsWith(prefix + ".", StringComparison.Ordinal);
    }

    /// <summary>Walks out of nested types to the type declared directly in a namespace.</summary>
    /// <param name="type">The type, possibly nested.</param>
    /// <returns>The outermost declaring type.</returns>
    private static Type Outermost(Type type)
    {
        while (type.DeclaringType is not null)
        {
            type = type.DeclaringType;
        }

        return type;
    }

    /// <summary>
    /// Tells whether a type was generated by the compiler (closures, state machines, generated regexes).
    /// </summary>
    /// <param name="type">The type.</param>
    /// <returns>True when its name carries a compiler-generated marker.</returns>
    private static bool IsCompilerGenerated(Type type)
    {
        return type.Name.Contains('<') || type.Name.Contains('>');
    }

    /// <summary>Collects the plugin types a type names in its signatures and in the bodies of its methods.</summary>
    /// <param name="type">The type to read.</param>
    /// <returns>The plugin types it refers to, generic arguments and element types unwrapped.</returns>
    private static IEnumerable<Type> Referenced(Type type)
    {
        var found = new List<Type?> { type.BaseType };
        found.AddRange(type.GetInterfaces());
        found.AddRange(type.GetFields(AllMembers).Select(field => field.FieldType));
        found.AddRange(type.GetProperties(AllMembers).Select(property => property.PropertyType));
        foreach (var method in type.GetMethods(AllMembers))
        {
            found.Add(method.ReturnType);
            found.AddRange(method.GetParameters().Select(parameter => parameter.ParameterType));
            found.AddRange(BodyReferences(method));
        }

        foreach (var constructor in type.GetConstructors(AllMembers))
        {
            found.AddRange(constructor.GetParameters().Select(parameter => parameter.ParameterType));
            found.AddRange(BodyReferences(constructor));
        }

        return found
            .Where(candidate => candidate is not null)
            .SelectMany(candidate => Unwrap(candidate!))
            .Where(candidate => candidate.Assembly == Plugin)
            .Distinct();
    }

    /// <summary>Unwraps arrays, references and generic arguments down to the types they are made of.</summary>
    /// <param name="type">The type to unwrap.</param>
    /// <returns>The type itself and every type inside it.</returns>
    private static IEnumerable<Type> Unwrap(Type type)
    {
        if (type.HasElementType)
        {
            return Unwrap(type.GetElementType()!);
        }

        var inner = type.IsGenericType ? type.GetGenericArguments().SelectMany(Unwrap) : [];
        return inner.Append(type);
    }

    /// <summary>
    /// Collects the types a method body names: the instructions that carry a member or type token (calls, object
    /// creations, field accesses, casts, type tokens) are read and their tokens resolved.
    /// </summary>
    /// <param name="method">The method or constructor.</param>
    /// <returns>The types the token owners, fields, returns and parameters are declared with.</returns>
    private static IEnumerable<Type> BodyReferences(MethodBase method)
    {
        var il = method.GetMethodBody()?.GetILAsByteArray();
        if (il is null)
        {
            return [];
        }

        var typeArguments = method.DeclaringType is { IsGenericType: true } owner ? owner.GetGenericArguments() : null;
        var methodArguments = method.IsGenericMethod ? method.GetGenericArguments() : null;
        var found = new List<Type>();
        var position = 0;
        while (position < il.Length)
        {
            var opcode = ReadOpCode(il, ref position);
            if (opcode.OperandType is OperandType.InlineMethod
                or OperandType.InlineField
                or OperandType.InlineType
                or OperandType.InlineTok)
            {
                var token = BitConverter.ToInt32(il, position);
                found.AddRange(TypesOf(method.Module.ResolveMember(token, typeArguments, methodArguments)!));
            }

            position += OperandSize(opcode, il, position);
        }

        return found;
    }

    /// <summary>Reads the instruction at a position and moves past its code.</summary>
    /// <param name="il">The IL of the method.</param>
    /// <param name="position">Where the instruction starts; moved to where its operand starts.</param>
    /// <returns>The instruction.</returns>
    private static OpCode ReadOpCode(byte[] il, ref int position)
    {
        var first = il[position++];
        short value = first == TwoByteOpCodePrefix ? unchecked((short)((first << 8) | il[position++])) : first;
        return OpCodesByValue[value];
    }

    /// <summary>Gets the number of bytes an instruction's operand takes.</summary>
    /// <param name="opcode">The instruction.</param>
    /// <param name="il">The IL of the method.</param>
    /// <param name="position">Where the operand starts.</param>
    /// <returns>The size in bytes.</returns>
    private static int OperandSize(OpCode opcode, byte[] il, int position)
    {
        return opcode.OperandType switch
        {
            OperandType.InlineNone => 0,
            OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
            OperandType.InlineVar => 2,
            OperandType.InlineI8 or OperandType.InlineR => 8,
            OperandType.InlineSwitch => sizeof(int) + (BitConverter.ToInt32(il, position) * sizeof(int)),
            _ => sizeof(int),
        };
    }

    /// <summary>Lists the types a resolved member of a method body brings in.</summary>
    /// <param name="member">The type, field or method the instruction names.</param>
    /// <returns>The type or the owner of the member, and for a field its type, for a method its signature.</returns>
    private static IEnumerable<Type> TypesOf(MemberInfo member)
    {
        return member switch
        {
            Type type => new[] { type },
            FieldInfo field => new[] { field.DeclaringType!, field.FieldType },
            MethodInfo method => method.GetParameters()
                .Select(parameter => parameter.ParameterType)
                .Append(method.DeclaringType!)
                .Append(method.ReturnType),
            MethodBase constructor => constructor.GetParameters()
                .Select(parameter => parameter.ParameterType)
                .Append(constructor.DeclaringType!),
            _ => Array.Empty<Type>(),
        };
    }
}
