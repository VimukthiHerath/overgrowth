using System.Collections.Generic;
using UnityEngine;

namespace Overgrowth.Medic
{
    public interface IMedicDoor
    {
        Vector3 DoorwayCenter { get; }
        Vector3 DoorwayNormal { get; }
        float SwingReach { get; }
        void RequestOpen();
    }

    public static class MedicDoorways
    {
        internal static readonly HashSet<IMedicDoor> Active = new();
        public static void Register(IMedicDoor door) => Active.Add(door);
        public static void Unregister(IMedicDoor door) => Active.Remove(door);
    }
}
