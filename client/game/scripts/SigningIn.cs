using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography.X509Certificates;
using System.Threading.Tasks;
using Godot;
using Soulbound.Accounts;

namespace Soulbound.Game;

/// <summary>
/// "--gate=127.0.0.1:7700": sign in at a gate on this machine, and enter the Sunfields under the soul's own name, see server/accounts/README.md. Everything the game and the server say to each other is encrypted. "--certificate=FILE" says where the gate's public half is, if not in its usual place.
/// "--sign-in-trial=NAME" lets the game type for itself, with the password in SOULBOUND_TRIAL_PASSWORD, and "--sign-in-shots=FOLDER" saves a picture of every page and of the chat.
/// </summary>
public partial class Main
{
    private SignInScreen? _door;
    private GateLine? _gate;
    private IPEndPoint _gateAt = null!;

    private void BeginSigningIn(string at)
    {
        _gateAt = IPEndPoint.Parse(at); _camera.Position = Vector3.Zero; GetViewport().Disable3D = true; OpenDoor(SignInScreen.Page.SignIn); Hold(false);
        if (Asked("--sign-in-shots") is { } folder) ShootSigningIn(folder); else if (Asked("--sign-in-trial") is { } name) TrySigningIn(name);
    }

    private void OpenDoor(SignInScreen.Page page, Why? why = null, bool idle = false)
    {
        AddChild(_door = new SignInScreen()); _door.Setup(_content, page, why, idle); _door.Closed += () => { SetProcess(false); Closing.Quit(GetTree()); };
        _door.Signs += (who, password) => Ask(g => g.SignIn(who, password)); _door.Joins += (who, password) => Ask(g => g.Join(who, password)); _door.Names += name => Ask(g => g.Call(name));
    }

    /// <summary>Ask the gate for something, and go on to wherever that leads: to the soul's name, or into the world.</summary>
    private async void Ask(Func<GateLine, Task> what)
    {
        try
        {
            var renewed = _gate is null or { Lost: true }; if (renewed) { if (_door!.Now == SignInScreen.Page.Name) { _door.Show(SignInScreen.Page.SignIn); throw new RefusedException(Why.NotSignedIn); } _gate = await OpenGate(); }
            await what(_gate!); if (_gate!.Name is null) { _door!.Show(SignInScreen.Page.Name); return; }
            var entry = await _gate.Enter(); _door!.QueueFree(); _door = null; GetViewport().Disable3D = false; BeginTogether(entry.Region, entry); BeginChat();
        }
        catch (RefusedException e) { _door?.Refuse(e.Why, e.Seconds); }
    }

    private async Task<GateLine> OpenGate()
    {
        // A gate on this machine made its certificate itself, so the game has to know it. Any other gate needs a real one.
        var file = Asked("--certificate") ?? Path.Combine(GateLine.Folder, GateLine.Public); X509Certificate2? known = null;
        if (IPAddress.IsLoopback(_gateAt.Address)) try { known = X509CertificateLoader.LoadCertificateFromFile(file); } catch (Exception e) when (e is IOException or System.Security.Cryptography.CryptographicException or UnauthorizedAccessException) { throw new RefusedException(Why.Unreachable); }
        return await GateLine.Open(_gateAt.Address.ToString(), _gateAt.Port, known);
    }

    private void StepSigningIn(double delta) { _door!.Step(); _played += delta; }

    /// <summary>Somebody else signed in to the account, or a moderator ended it, or nobody pressed anything for too long, so this game has nothing more to do here.</summary>
    private void BeSignedOut()
    {
        var idle = _link!.SentOut; if (idle) { _line!.Send(_link.Bye()); _ = _gate?.DisposeAsync().AsTask(); }
        GD.Print(idle ? "Signed out, because nothing was pressed for so long" : _gate!.Out is { } said ? $"Signed out: {said}" : "Signed out, because the account was signed in to somewhere else"); _chat?.QueueFree(); _chat = null; _line!.Dispose(); _line = null; if (_hud is not null) _hud.Visible = false; if (_waiting is not null) _waiting.Text = ""; GetViewport().Disable3D = true; Hold(false); OpenDoor(SignInScreen.Page.Taken, idle ? null : _gate!.Out, idle);
        if (Asked("--sign-in-trial") is not null) { SetProcess(false); Closing.Quit(GetTree()); }
    }

    // ---- trials ------------------------------------------------------------------------------------

    private async Task Settled() { do await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); while (_door is { Busy: true }); }
    private void Type(string field, string what) => _door!.Fields[field].Text = what;
    private async Task PressOn(string button) { _door!.Buttons[button].EmitSignal(BaseButton.SignalName.Pressed); await Settled(); }

    private async void TrySigningIn(string name)
    {
        var password = System.Environment.GetEnvironmentVariable("SOULBOUND_TRIAL_PASSWORD") ?? ""; var fine = true;
        void Must(bool so, string what) { GD.Print($"{(so ? "ok  " : "FAIL")} {what}"); fine &= so; }
        string Word(Why why) => ChatBox.Words(_content, why, 0);
        try
        {
            await Settled(); if (password.Length == 0) throw new InvalidOperationException("SOULBOUND_TRIAL_PASSWORD is empty");
            Type("sign_in", name); Type("password", "not the password at all"); await PressOn("go"); Must(_door?.Wrong == Word(Why.WrongPair), "a wrong password is refused"); Must(_door!.Fields["password"].Text == "", "and has to be typed again");
            if (Asked("--known") is null)
            {
                await PressOn("new"); Must(_door.Fields["sign_in"].Text == name, "the sign-in name is still there"); Type("password", password); Type("repeat", password + "x"); await PressOn("join"); Must(_door.Wrong == Ui.Word(_content, "sign.unequal"), "two different passwords are refused");
                Type("password", "short"); Type("repeat", "short"); await PressOn("join"); Must(_door.Wrong == Word(Why.PasswordShort), "a short password is refused");
                Type("password", password); Type("repeat", password); await PressOn("join"); Must(_door.Now == SignInScreen.Page.Name, "the account is made, and the soul needs a name");
                Type("name", "Al"); await PressOn("enter"); Must(_door.Wrong == Word(Why.NameLength), "a short name is refused"); Type("name", "Moderator"); await PressOn("enter"); Must(_door.Wrong == Word(Why.NameRefused), "a name with a say is refused"); Type("name", name); await PressOn("enter");
            }
            else { Type("password", password); await PressOn("go"); }
            Must(_door is null && _line is not null, $"{name} may enter"); if (_door is not null) GD.Print($"The page says: {_door.Wrong}");
        }
        catch (Exception e) { GD.Print($"FAIL {e.GetType().Name}: {e.Message}"); fine = false; }
        if (!fine) { SetProcess(false); Closing.Quit(GetTree(), 1); }
    }

    private async void ShootSigningIn(string folder)
    {
        Directory.CreateDirectory(folder);
        async Task Save(string name) { for (var i = 0; i < 4; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(Path.Combine(folder, name + ".png")); var over = Ui.Spilling(this); GD.Print($"{(over.Count == 0 ? "Saved" : "FAIL words past the edge on")} {name}"); }
        await Save("sign-in"); _door!.Refuse(Why.Wait, 840); await Save("wait"); _door.Show(SignInScreen.Page.New); Type("sign_in", "ada"); Type("password", "twelve or more"); await Save("new"); _door.Show(SignInScreen.Page.Name); Type("name", "Ada"); _door.Refuse(Why.NameTaken); await Save("name"); _door.Show(SignInScreen.Page.Taken); await Save("taken"); _door.Visible = false; OpenDoor(SignInScreen.Page.Taken, idle: true); await Save("idle"); _door.Visible = false; await ShootChat(Save);
        SetProcess(false); Closing.Quit(GetTree());
    }
}
