using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using DeliveryGame.Contracts;
using DeliveryGame.Transport;
using Godot;

namespace DeliveryGame.RecoveryTests;
public partial class DrivingRolloverTest : Node3D
{
    private VehicleAuthority car=null!;
    private readonly Dictionary<ulong,PlayerSnapshot> actors=new();
    private ulong request;
    private CommandKey Key()=>new(1,1,++request,request);
    private async Task Frames(int n) { for(int i=0;i<n;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    public override async void _Ready()
    {
        try
        {
            var ground=new StaticBody3D();
            ground.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=new(500,.2f,500) }, Position=Vector3.Down*.1f }); AddChild(ground);
            var wedge=new StaticBody3D();
            wedge.AddChild(new CollisionShape3D { Shape=new ConvexPolygonShape3D { Points=new[] {
                new Vector3(.6f,0,-10),new Vector3(1.8f,0,-10),new Vector3(.6f,0,-60),
                new Vector3(1.8f,0,-60),new Vector3(.6f,3,-60),new Vector3(1.8f,3,-60) } } });
            AddChild(wedge);
            car=new VehicleAuthority { Position=new(0,.1f,12), Players=()=>actors.Values }; AddChild(car); await Frames(90);
            if (car.GlobalBasis.Y.Dot(Vector3.Up)<.8f) throw new InvalidOperationException("vehicle overturned before driving");
            var p=car.ToGlobal(new(-2,1.3f,-3.1f)); actors[1]=new(1,car.Stamp,new(p,Quaternion.Identity,Vector3.Zero,Vector3.Zero,0),PlayerLifeState.Active,LocomotionMode.OnFoot,"standing",null,null,null,null,80);
            car.RequestSetDoor(Key(),100,"driver",true,0); car.RequestEnterSeat(Key(),100,"driver");
            var load=new RigidBody3D { Mass=200, Position=car.ToGlobal(new(.8f,2.7f,2)) };
            load.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=Vector3.One*.5f } }); AddChild(load);
            car.CargoBodies=()=>new[]{load};
            float lowest=1;
            var start=car.GlobalPosition;
            for(int i=0;i<1800;i++)
            {
                car.SubmitDriveInput(Key(),100,new(1,0,false)); await Frames(1);
                lowest=Math.Min(lowest,car.GlobalBasis.Y.Dot(Vector3.Up));
                if(lowest<.3f) break;
            }
            GD.Print($"DRIVING_ROLLOVER up={lowest} position={car.GlobalPosition} velocity={car.LinearVelocity}");
            if(lowest>=.3f || car.GlobalPosition.DistanceTo(start)<2 || car.GlobalPosition.Y < -1)
                throw new InvalidOperationException("driving with high offset load did not overturn on the test road");
            GD.Print("E07_DRIVING_OK"); GetTree().Quit();
        }
        catch(Exception e) { GD.PushError(e.ToString()); GetTree().Quit(1); }
    }
}
