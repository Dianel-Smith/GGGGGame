using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DeliveryGame.Contracts;
using DeliveryGame.DeliveryFlow;
using Godot;

namespace DeliveryGame.IncidentTests;
public partial class RiderEvasionTest : Node3D
{
    private readonly Dictionary<ulong, PlayerSnapshot> actors = new();
    private DeliveryAuthority world = null!;
    private ulong request;
    private CommandKey Key() => new(world.ReadOrder().Stamp.RoundEpoch, 1, ++request, request);
    private async Task Frames(int count) { for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
    private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); GD.Print("PASS " + message); }
    public override async void _Ready()
    {
        try
        {
            world = new DeliveryAuthority { Players = () => actors.Values, ScheduleIncidents = false };
            AddChild(world); await Frames(90);
            var car = world.Vehicle;
            var pos = car.ToGlobal(new(-2, 1.3f, -3.1f));
            actors[1] = new(1, car.Stamp, new(pos, Quaternion.Identity, Vector3.Zero, Vector3.Zero, 0),
                PlayerLifeState.Active, LocomotionMode.OnFoot, "standing", null, null, null, null, 80);
            car.RequestSetDoor(Key(), 100, "driver", true, 0);
            car.RequestEnterSeat(Key(), 100, "driver");
            world.RequestStartOrder(Key());
            var ball = world.Cargo.Bodies[400];
            ball.GlobalPosition = car.ToGlobal(new(0, 1.3f, 3.3f));
            await Frames(90);
            var incident = world.Incidents;
            incident.WarnSeconds = .1f; incident.RecoverySeconds = .2f; incident.CooldownSeconds = 0;
            Check(incident.Start("cow_rider", car.GlobalPosition), "horn scenario starts");
            for (int i = 0; i < 600; i++)
            {
                await Frames(1);
                if (incident.ReadIncidents()[0].State is CowRiderState state && state.AttemptStage == "TryingLatch" && state.Progress01 > .2f) break;
            }
            var before = (CowRiderState)incident.ReadIncidents()[0].State!;
            Check(before.AttemptStage == "TryingLatch", "rider reached latch");
            car.RequestHorn(Key(), 100); await Frames(1);
            var interrupted = (CowRiderState)incident.ReadIncidents()[0].State!;
            Check(interrupted.AttemptStage == "HornInterrupted", "horn interrupts rider");
            await Frames(60);
            var during = (CowRiderState)incident.ReadIncidents()[0].State!;
            Check(during.AttemptStage == "HornInterrupted" && Math.Abs(during.Progress01 - before.Progress01) < .02f, "horn pauses latch progress");
            await Frames(80);
            Check(((CowRiderState)incident.ReadIncidents()[0].State!).AttemptStage != "HornInterrupted", "rider resumes after horn delay");
            incident.Cancel();
            Check(world.Cargo.ReadCargo(400)!.Status == CargoStatus.Pending, "interruption and cancellation preserve cargo");
            Check(incident.Start("cow_rider", car.GlobalPosition), "escape scenario starts");
            var start = car.GlobalPosition;
            for (int i = 0; i < 1200 && incident.ReadIncidents()[0].Stage != IncidentStage.Resolved; i++)
            {
                car.SubmitDriveInput(Key(), 100, new(1, 0, false));
                await Frames(1);
            }
            var end = incident.ReadIncidents()[0];
            GD.Print($"EVASION result={end.ResolvedReason} distance={car.GlobalPosition.DistanceTo(start)}");
            Check(end.Stage == IncidentStage.Resolved && end.ResolvedReason == "VehicleEscaped", "driving creates lasting distance and ends pursuit");
            Check(car.GlobalPosition.DistanceTo(start) > 10 && world.Cargo.ReadCargo(400)!.Status == CargoStatus.Pending, "driven escape preserves cargo");
            GD.Print("E06_EVASION_OK"); GetTree().Quit();
        }
        catch (Exception error) { GD.PushError(error.ToString()); GetTree().Quit(1); }
    }
}
