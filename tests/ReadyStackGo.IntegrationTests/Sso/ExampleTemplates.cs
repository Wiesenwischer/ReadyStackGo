namespace ReadyStackGo.IntegrationTests.Sso;

/// <summary>
/// The identity provider templates under examples/identity-provider-templates, copied next to
/// the tests as the very files a distribution or operator puts into the templates directory.
/// </summary>
public static class ExampleTemplates
{
    public const string AmsIdentity = "ams-identity";

    public static string Directory => Path.Combine(AppContext.BaseDirectory, "ExampleTemplates");

    /// <summary>Copies one example template into a templates directory (IdentityProviderTemplates:Path).</summary>
    public static void CopyTo(string templatesDirectory, string id)
    {
        var source = Path.Combine(Directory, id);
        var target = Path.Combine(templatesDirectory, id);
        System.IO.Directory.CreateDirectory(target);
        foreach (var file in System.IO.Directory.GetFiles(source))
        {
            File.Copy(file, Path.Combine(target, Path.GetFileName(file)), overwrite: true);
        }
    }
}
