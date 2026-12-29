using Mono.Cecil;

// Usage: RefCheck <assembly> <search dirs...>
var resolver = new DefaultAssemblyResolver();
foreach (var dir in args.Skip(1)) resolver.AddSearchDirectory(dir);
var module = ModuleDefinition.ReadModule(args[0], new ReaderParameters { AssemblyResolver = resolver });
var missing = 0;
foreach (var type in module.GetTypeReferences())
{
    try { if (type.Resolve() == null) { Console.WriteLine($"Missing type {type.FullName}"); missing++; } }
    catch (Exception ex) { Console.WriteLine($"Missing type {type.FullName}: {ex.Message}"); missing++; }
}
foreach (var member in module.GetMemberReferences())
{
    try
    {
        IMemberDefinition? found = member is MethodReference method ? method.Resolve() : ((FieldReference)member).Resolve();
        if (found == null) { Console.WriteLine($"Missing member {member.FullName}"); missing++; }
    }
    catch (Exception ex) { Console.WriteLine($"Missing member {member.FullName}: {ex.Message}"); missing++; }
}
Console.WriteLine($"{module.Name}: {missing} missing references");
return missing == 0 ? 0 : 1;
