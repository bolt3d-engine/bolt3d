using System.Globalization;
using PhysicsTrial;

// Throwaway trial: which unit scale do BepuPhysics 2 and Aether.Physics2D expect?
// Headless; prints Markdown tables. Usage: dotnet run -c Release [bepu|aether|followup|bounce]
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
Console.OutputEncoding = System.Text.Encoding.UTF8;

string which = args.Length > 0 ? args[0] : "all";
Console.WriteLine($"BepuPhysics {typeof(BepuPhysics.Simulation).Assembly.GetName().Version}, " +
                  $"Aether.Physics2D {typeof(nkast.Aether.Physics2D.Dynamics.World).Assembly.GetName().Version}, " +
                  $".NET {Environment.Version}, {Environment.ProcessorCount} logical processors\n");
if (which is "all" or "bepu") BepuTrial.Run();
if (which is "all" or "aether") AetherTrial.Run();
if (which is "all" or "followup") BepuFollowUp.Run();
if (which is "all" or "bounce") BepuBounceTrial.Run();
