using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>Documentation captures of the depot from the built game: -ttDepotShots folder. Walks the hall (eyes, chase, overview), opens each list, starts the shift, then quits.</summary>
    public sealed class DepotShots : MonoBehaviour
    {
        public DemoGame Game; public string Folder;

        public static string RequestedFolder()
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, "-ttDepotShots");
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(Folder);
            yield return new WaitForSeconds(3f);                 // the city streams in around the camera
            var depot = Game.Depot; depot.Enabled = true;
            depot.EnterSolo();
            for (int i = 0; i < 20; i++) yield return null;
            yield return Capture("depot_arrival");

            bool firstPerson = Game.FirstPerson;                  // through the eyes at the spawn, looking at the parked buses
            if (!firstPerson) Game.SetFirstPerson(true);
            for (int i = 0; i < 6; i++) yield return null;
            yield return Capture("depot_first_person");
            Game.SetFirstPerson(false); for (int i = 0; i < 20; i++) yield return null;
            yield return Capture("depot_third_person");
            Game.SetFirstPerson(firstPerson);

            depot.FreeCamera = true;                              // the inside of the hall from a high corner above the desk
            var c = Game.Camera.transform; var w = depot.World;
            Game.Camera.fieldOfView = 70f; Game.Camera.nearClipPlane = 0.1f;
            c.position = new Vector3(w.MinX + 2f, DepotHall.Floor + 7.2f, w.MinZ + 1.5f); c.LookAt(new Vector3(w.CentreX + 6f, 0f, w.MinZ + 18f));
            for (int i = 0; i < 6; i++) yield return null;
            yield return Capture("depot_overview");
            depot.FreeCamera = false;

            depot.StandAt(DepotSpotKind.RouteBoard); for (int i = 0; i < 20; i++) yield return null;
            yield return Capture("depot_route_board");
            depot.Open(DepotSpotKind.RouteBoard); depot.Screen.Move(2); depot.Screen.Confirm();
            for (int i = 0; i < 4; i++) yield return null;
            yield return Capture("depot_route_choice");
            depot.Screen.Close();

            depot.StandAt(DepotSpotKind.BusBay); for (int i = 0; i < 20; i++) yield return null;
            depot.Open(DepotSpotKind.BusBay); depot.Screen.Move(1); depot.Screen.Confirm();
            for (int i = 0; i < 4; i++) yield return null;
            yield return Capture("depot_bus_choice");
            depot.Screen.Close(); for (int i = 0; i < 20; i++) yield return null;
            yield return Capture("depot_bus_bay");

            depot.StandAt(DepotSpotKind.Dispatch); for (int i = 0; i < 20; i++) yield return null;
            depot.Open(DepotSpotKind.Dispatch);
            for (int i = 0; i < 4; i++) yield return null;
            yield return Capture("depot_dispatcher");
            depot.StartShift();
            for (int i = 0; i < 30; i++) yield return null;
            yield return Capture("depot_shift_started");
            Debug.Log("ttDepotShots done");
            Application.Quit();
        }

        IEnumerator Capture(string name)
        {
            yield return new WaitForEndOfFrame();
            var image = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), image.EncodeToPNG());
            Destroy(image);
        }
    }
}
