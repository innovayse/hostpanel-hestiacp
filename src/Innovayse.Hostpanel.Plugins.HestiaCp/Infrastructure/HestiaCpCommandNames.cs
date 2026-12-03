using Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure.Enums;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure;

/// <summary>The names HestiaCP knows its commands by, in the one place they are written.</summary>
internal static class HestiaCpCommandNames
{
    /// <summary>The value of the last argument that asks a list command for JSON.</summary>
    public const string JsonFormat = "json";

    /// <summary>Gives the name of a command on the wire.</summary>
    /// <param name="command">The command.</param>
    /// <returns>The name HestiaCP expects in the <c>cmd</c> field.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="command"/> is not a defined command.</exception>
    public static string For(HestiaCpCommand command)
    {
        return command switch
        {
            HestiaCpCommand.AddUser => "v-add-user",
            HestiaCpCommand.AddDomain => "v-add-domain",
            HestiaCpCommand.SuspendUser => "v-suspend-user",
            HestiaCpCommand.UnsuspendUser => "v-unsuspend-user",
            HestiaCpCommand.DeleteUser => "v-delete-user",
            HestiaCpCommand.ChangeUserPackage => "v-change-user-package",
            HestiaCpCommand.ChangeUserPassword => "v-change-user-password",
            HestiaCpCommand.ListUser => "v-list-user",
            HestiaCpCommand.ListUsers => "v-list-users",
            HestiaCpCommand.ListWebDomains => "v-list-web-domains",
            HestiaCpCommand.ListUserPackages => "v-list-user-packages",
            HestiaCpCommand.ListSysConfig => "v-list-sys-config",
            HestiaCpCommand.ListSysIps => "v-list-sys-ips",
            HestiaCpCommand.ListSysShells => "v-list-sys-shells",
            HestiaCpCommand.ChangeUserShell => "v-change-user-shell",
            HestiaCpCommand.ScheduleLetsEncryptDomain => "v-schedule-letsencrypt-domain",
            _ => throw new ArgumentOutOfRangeException(
                nameof(command), command, "Not a HestiaCP command of this plugin."),
        };
    }
}
