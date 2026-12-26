using System;
using System.IO;
using System.IO.MemoryMappedFiles;

/// What the goose is up to, and what the cat may ask of it.
public enum Doing { other, wander, steal, mud, fetch, visit, flee, sit, follow, chase }
public enum Ask { nothing, flee, visit, letGo, honk, sit, follow, chase, done, steal }

/// A scrap of memory that the cat and the goose both look at. It never leaves this computer. Places are pixels, y down.
public sealed class Link : IDisposable
{
    public const string Name = @"Local\CatCursor.Goose";
    readonly MemoryMappedFile file; readonly MemoryMappedViewAccessor a;
    Link(MemoryMappedFile f) { file = f; a = f.CreateViewAccessor(0, 128); }
    public static Link Create(string name = Name) => new Link(MemoryMappedFile.CreateOrOpen(name, 128));
    public static Link Find(string name = Name) { try { return new Link(MemoryMappedFile.OpenExisting(name)); } catch (FileNotFoundException) { return null; } }
    public void Dispose() { a.Dispose(); file.Dispose(); }

    int I(int at) => a.ReadInt32(at); float F(int at) => a.ReadSingle(at);
    // Written by the cat
    public int CatBeat { get => I(0); set => a.Write(0, value); }           // changes all the time while the cat is there
    public float CatX { get => F(4); set => a.Write(4, value); }
    public float CatY { get => F(8); set => a.Write(8, value); }
    public bool HandsOff { get => I(12) != 0; set => a.Write(12, value ? 1 : 0); }      // leave the mouse alone now
    public bool GoHome { get => I(16) != 0; set => a.Write(16, value ? 1 : 0); }
    public float RoomX { get => F(28); set => a.Write(28, value); }         // how close the goose may come: half as wide, and half as high
    public float RoomY { get => F(32); set => a.Write(32, value); }
    public bool Held { get => I(36) != 0; set => a.Write(36, value ? 1 : 0); }          // the person carries the goose to HeldX, HeldY
    public float HeldX { get => F(40); set => a.Write(40, value); }
    public float HeldY { get => F(44); set => a.Write(44, value); }
    public bool Wild { get => I(48) != 0; set => a.Write(48, value ? 1 : 0); }          // destructive mode: never let go of the mouse
    public int AskCount => I(20);
    public Ask Asked => (Ask)I(24);
    public void Send(Ask what) { a.Write(24, (int)what); a.Write(20, I(20) + 1); }
    // Written by the goose
    public int GooseBeat { get => I(64); set => a.Write(64, value); }
    public float GooseX { get => F(68); set => a.Write(68, value); }
    public float GooseY { get => F(72); set => a.Write(72, value); }
    public Doing Doing { get => (Doing)I(76); set => a.Write(76, (int)value); }
    public int Honks { get => I(80); set => a.Write(80, value); }
    public int ScreenW { get => I(84); set => a.Write(84, value); }         // the main screen as the goose measures it: Windows may tell it smaller numbers
    public int ScreenH { get => I(88); set => a.Write(88, value); }
}
