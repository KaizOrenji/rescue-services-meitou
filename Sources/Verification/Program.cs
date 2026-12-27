using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using Meitou.Data.Fcs;

if (args.Length < 2)
{
    Console.Error.WriteLine("Verification <Meitou> package <mod> | Verification <Meitou> verify <Kenshi data> <mod> <en_GB|fr_FR>");
    return 2;
}

string game = Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving += (context, name) =>
{
    string path = Path.Combine(game, name.Name + ".dll");
    return File.Exists(path) ? context.LoadFromAssemblyPath(path) : null;
};
return Run(args[1..]);

[MethodImpl(MethodImplOptions.NoInlining)]
static int Run(string[] args)
{
    if (args is ["package", var mod])
    {
        string path = Path.Combine(mod, "Rescue Services.mod");
        FcsWriter.WriteFile(new FcsFile { Author = "Kenshi Meitou", Description = "Rescue Services", NextId = 1 }, path);
        return FcsReader.ReadFile(path).Records.Count == 0 ? 0 : 1;
    }

    if (args is ["verify", var install, var staged, var language] && language is "en_GB" or "fr_FR")
    {
        Meitou.Data.World.LoadCaches.Root = Path.Combine(AppContext.BaseDirectory, "cache");
        Integration.Run(install, staged, language);
        return 0;
    }

    return 2;
}


