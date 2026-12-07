using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DeliveryGame.Contracts;
using DeliveryGame.DeliveryFlow;
using Godot;

namespace DeliveryGame.IncidentTests;
public partial class RiderDoorTest : Node3D
{
    private DeliveryAuthority world = null!;
    private readonly Dictionary<ulong,PlayerSnapshot> actors = new();
    private ulong request;
    private CommandResolution? result;
    private CommandKey Key(ulong player=1)=>new(1,player,++request,request);
    private void Actor(ulong id,Vector3 position)=>actors[id]=new(id,world.Vehicle.Stamp,new(position,Quaternion.Identity,Vector3.Zero,Vector3.Zero,0),PlayerLifeState.Active,LocomotionMode.OnFoot,"standing",null,null,null,null,80);
    private async Task Frames(int count){for(int i=0;i<count;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
    private static void Check(bool ok,string text){if(!ok)throw new InvalidOperationException(text);GD.Print("PASS "+text);}
    public override async void _Ready()
    {
        try
        {
            world=new DeliveryAuthority{Players=()=>actors.Values,ScheduleIncidents=false};
            AddChild(world);await Frames(90);
            var car=world.Vehicle;var cargo=world.Cargo;var incident=world.Incidents;
            car.CommandResolved+=r=>result=r;
            Actor(1,car.ToGlobal(new(-2,1.3f,-3.1f)));
            car.RequestSetDoor(Key(),100,"driver",true,0);car.RequestEnterSeat(Key(),100,"driver");world.RequestStartOrder(Key());
            var ball=cargo.Bodies[400];ball.GlobalPosition=car.ToGlobal(new(0,1.3f,3.3f));await Frames(90);
            incident.WarnSeconds=.1f;incident.RecoverySeconds=.2f;incident.CooldownSeconds=0;
            Check(incident.Start("cow_rider",car.GlobalPosition),"rider started");
            for(int i=0;i<1100;i++)
            {
                await Frames(1);
                if(((CowRiderState)incident.ReadIncidents()[0].State!).AttemptStage=="Dragging")break;
            }
            Check(((CowRiderState)incident.ReadIncidents()[0].State!).AttemptStage=="Dragging","rider begins actual drag");
            car.RequestHorn(Key(),100);Check(result?.Code==ResultCode.Accepted,"driver interrupts with horn");
            car.RequestExitSeat(Key());Check(result?.Code==ResultCode.Accepted,"driver exits vehicle");
            Actor(1,car.ToGlobal(new(0,1.5f,5.3f)));
            uint Rev(string id)=>car.ReadVehicle(100)!.Doors.Single(d=>d.DoorId==id).Revision;
            car.RequestSetDoor(Key(),100,"rear_left",false,Rev("rear_left"));Check(result?.Code==ResultCode.Accepted,$"left door closes {result}");
            car.RequestSetDoor(Key(),100,"rear_right",false,Rev("rear_right"));Check(result?.Code==ResultCode.Accepted,$"right door closes {result}");
            car.RequestSetRearLatch(Key(),100,true,Rev("rear_left"));Check(result?.Code==ResultCode.Accepted,$"latch engages {result}");
            await Frames(1);
            Check(cargo.ReadCargo(400)!.Status==CargoStatus.Pending && ((CowRiderState)incident.ReadIncidents()[0].State!).TargetCargoId==null,"closing interrupts drag without confirming theft");
            await Frames(149);
            var state=car.ReadVehicle(100)!;
            Check(state.Doors.Where(d=>d.DoorId.StartsWith("rear")).All(d=>!d.Open && d.LatchState==DoorLatchState.Latched),"both doors remain closed and latched during renewed attempt");
            GD.Print("E06_DOOR_DEFENSE_OK");GetTree().Quit();
        }
        catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
    }
}
