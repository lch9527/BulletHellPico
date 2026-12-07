using System.Collections.Generic;
using UnityEngine;

namespace HandFleet
{
    public enum FleetSpeaker { Haven, Warden }
    public readonly struct FleetVoiceLine
    {
        public readonly string Id, Text, Direction; public readonly FleetSpeaker Speaker;
        public FleetVoiceLine(string id,FleetSpeaker speaker,string text,string direction) { Id=id; Speaker=speaker; Text=text; Direction=direction; }
        // What the subtitle shows: the speaker's name, then the line.
        public string Subtitle => (Speaker==FleetSpeaker.Haven?"HAVEN: ":"WARDEN: ")+Text;
    }

    // The arcade flight's story, as radio lines (2026-12 playtest pass 2; the recording script is
    // Docs/HandFleet_VoiceScript.md). HAVEN is the station's flight controller: calm, warm, dry. WARDEN is the enemy
    // warship's machine mind: slow, cold, few words; it speaks only in the rift and the boss fight. The player (KESTREL)
    // never speaks.
    // A line plays as a subtitle; when Resources/HandFleetVoice/<Id> (an AudioClip) exists it is also spoken, and the
    // subtitle stays for as long as the clip lasts. Until a line is recorded its subtitle is timed from its length.
    public static class FleetVoiceLines
    {
        public const string Folder="HandFleetVoice";
        public static readonly FleetVoiceLine[] All=
        {
            // ---- launch and the journey
            new("haven_launch",FleetSpeaker.Haven,"Kestrel, you're clear of the bay.\nWhatever comes through, it stops with you.","Steady, a little proud. The first thing the player hears."),
            new("haven_relaunch",FleetSpeaker.Haven,"Back in the fight.\nLet's try that again.","Encouraging, no blame."),
            new("haven_sector2",FleetSpeaker.Haven,"They're running for high orbit. Stay on them.\nI'll keep the lights on back here.","Urgent, then a dry aside."),
            new("haven_sector3",FleetSpeaker.Haven,"Lunar belt. Lots of rock, lots of places to hide.\nNot all of it is rock.","Wary. Lower voice on the second sentence."),
            new("haven_sector4",FleetSpeaker.Haven,"That tear in the sky is the rift.\nSomething big just woke up on the other side.","Awed and uneasy."),
            new("warden_contact",FleetSpeaker.Warden,"Small ship.\nYou are a long way from home.","First time we hear it. Slow, flat, almost curious."),
            // ---- supply dock
            new("haven_dock1",FleetSpeaker.Haven,"Supply pad is up.\nSet her down and pick your poison.","Brisk, friendly."),
            new("haven_dock2",FleetSpeaker.Haven,"Pad's up again.\nTake a breath, take a gun.","Relaxed."),
            new("haven_dock3",FleetSpeaker.Haven,"Last pad before the rift.\nChoose well.","Serious."),
            new("haven_dock_boss",FleetSpeaker.Haven,"One more resupply.\nAfter this, it's the Warden.","Quiet, bracing."),
            new("haven_pick1",FleetSpeaker.Haven,"Good choice.\nTry not to scratch it.","Dry humour."),
            new("haven_pick2",FleetSpeaker.Haven,"Fitted.\nGo make it count.","Short, confident."),
            new("haven_pick3",FleetSpeaker.Haven,"That'll leave a mark.\nOn them, hopefully.","Smiling."),
            new("haven_dock_missed",FleetSpeaker.Haven,"Pad's gone.\nYou'll manage without.","Shrug in the voice."),
            // ---- in the fight
            new("haven_squad1",FleetSpeaker.Haven,"Whole wing, gone. Beautiful.","Delighted, quick."),
            new("haven_squad2",FleetSpeaker.Haven,"Clean sweep, Kestrel.","Approving."),
            new("haven_combo",FleetSpeaker.Haven,"You're on a streak.\nDon't stop now.","Excited."),
            new("haven_shield_low",FleetSpeaker.Haven,"Shields are gone, Kestrel.\nFly like it matters.","Tense, close to the mic."),
            new("haven_nova_hint",FleetSpeaker.Haven,"Nova's charged. Pinch your free hand\nand clear the sky.","Instruction, clear and unhurried."),
            new("haven_roll_hint",FleetSpeaker.Haven,"Twist your ship hand to roll.\nNothing can touch you mid-spin.","Instruction, clear and unhurried."),
            // ---- the Warden
            new("haven_boss",FleetSpeaker.Haven,"That's the Warden. Guns first, then its shields.\nOne piece at a time.","Controlled fear. A plan, not a pep talk."),
            new("warden_boss",FleetSpeaker.Warden,"I have unmade a hundred stations.\nYours is next.","A statement of fact."),
            new("haven_pod_down",FleetSpeaker.Haven,"Weapon pod down!","Shouted, short."),
            new("haven_turret_down",FleetSpeaker.Haven,"Turret's scrap. Keep going.","Fast."),
            new("warden_guns",FleetSpeaker.Warden,"Weapons lost. Irrelevant.","No emotion at all."),
            new("haven_shields_up",FleetSpeaker.Haven,"Guns are gone, but it's raising shields.\nHit the three nodes on the ring.","Quick redirect."),
            new("haven_node_down",FleetSpeaker.Haven,"Node's out. It's flickering.","Hopeful."),
            new("haven_armour",FleetSpeaker.Haven,"Shields are down!\nPeel that armour off the core.","Rising energy."),
            new("warden_armour",FleetSpeaker.Warden,"You scratch at the door.\nIt will not open.","Contempt, very slow."),
            new("haven_petal_down",FleetSpeaker.Haven,"Plate's off. I can see the core.","Leaning in."),
            new("haven_core",FleetSpeaker.Haven,"Core's exposed.\nEverything you've got, Kestrel!","The big push."),
            new("warden_core",FleetSpeaker.Warden,"You cannot unmake me.","The first crack in its calm."),
            new("warden_core65",FleetSpeaker.Warden,"Recalculating.","Clipped. Something is wrong and it knows."),
            new("warden_core30",FleetSpeaker.Warden,"This... was not predicted.","Breaking up, slower."),
            new("haven_core30",FleetSpeaker.Haven,"It's coming apart. Finish it!","Shouting over noise."),
            // ---- endings
            new("warden_death",FleetSpeaker.Warden,"I... will be... remembered.","Fading out mid-word."),
            new("haven_victory",FleetSpeaker.Haven,"Warden is gone. The station's safe.\nCome home, Kestrel. First round's on me.","Relief, then warmth."),
            new("haven_endless",FleetSpeaker.Haven,"More of them coming through the rift.\nNo rest for you, Kestrel.","Rueful."),
            new("haven_defeat",FleetSpeaker.Haven,"Kestrel is down. Get back on the pad.\nWe're not done.","Firm. Not sad."),
            new("haven_endless_end",FleetSpeaker.Haven,"Kestrel's down, but the Warden went first.\nThat's a win in my book.","Proud."),
        };
        static Dictionary<string,int> index;
        public static bool Find(string id,out FleetVoiceLine line)
        {
            if(index==null) { index=new Dictionary<string,int>(); for(int i=0;i<All.Length;i++) index[All[i].Id]=i; }
            if(id!=null&&index.TryGetValue(id,out int at)) { line=All[at]; return true; }
            line=default; return false;
        }
        // Seconds a subtitle stays when the line has no recording yet: about 2.5 words a second plus a beat.
        public static float DraftSeconds(string text)
        {
            int words=1; foreach(char c in text) if(c==' '||c=='\n') words++;
            return Mathf.Max(2.2f,words/2.5f+1f);
        }
        static readonly Dictionary<string,AudioClip> clips=new();
        // The recording of a line, or null while it has none. Looked up once per session.
        public static AudioClip Clip(string id)
        {
            if(clips.TryGetValue(id,out var clip)) return clip;
            clip=Resources.Load<AudioClip>(Folder+"/"+id); clips[id]=clip; return clip;
        }
        public static void Forget() => clips.Clear();
    }
}
