namespace Battray.Tray;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        // Battray.exe --preview <pasta>: salva PNGs dos ícones (para conferir o visual).
        if (args is ["--preview", var dir]) { Preview.Save(dir); return; }
        if (args is ["--preview-icons", var iconDir]) { DeviceIcons.SaveSheet(iconDir); return; }
        // Battray.exe --demo: um ícone por estilo na bandeja, para comparar ao vivo.
        if (args is ["--demo"]) { ApplicationConfiguration.Initialize(); Preview.RunDemo(); return; }

        // Só uma instância: abrir de novo não duplica os ícones.
        using var mutex = new Mutex(true, @"Local\Battray.Tray", out bool first);
        if (!first) return;

        ApplicationConfiguration.Initialize();
        Application.Run(new TrayContext());
    }
}
