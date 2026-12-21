using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;

namespace ConsoleMode.Native;

[SupportedOSPlatform("windows")]
internal static class PortableProfileDirectory
{
    internal static void Ensure(string path, string sid)
    {
        var info = new DirectoryInfo(path);
        foreach (var directory in new[] { info, info.Parent })
            if (directory is { Exists: true } && (directory.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("O perfil portátil não pode ser redirecionado.");
        var existed = info.Exists;
        info.Create();
        var user = new SecurityIdentifier(sid);
        if (existed)
        {
            var owner = info.GetAccessControl(AccessControlSections.Owner).GetOwner(typeof(SecurityIdentifier));
            if (owner?.Value != sid && owner?.Value != new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null).Value)
                throw new UnauthorizedAccessException("O perfil portátil pertence a outro usuário.");
        }
        var security = new DirectorySecurity();
        security.SetOwner(user);
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        foreach (var identity in new[] { user, new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
                     new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null) })
            security.AddAccessRule(new FileSystemAccessRule(identity, FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        info.SetAccessControl(security);
    }
}
