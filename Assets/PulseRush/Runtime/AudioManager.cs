using System;
using UnityEngine;

namespace PulseRush
{
    public sealed class AudioManager : MonoBehaviour
    {
        AudioSource source;
        AudioSource musicSource;
        AudioClip musicLoop, resonanceLoop;
        AudioSource resonanceSource;
        int cleanStreak;
        AudioClip button, pass, crash, move, pulse, combo, ready, destruction, record;
        float nextMove, nextPickup;
        AudioClip[] flowNotes;
        public bool Sound { get; set; }
        public bool Vibration { get; set; }
        public bool Music { get; set; } = true;

        public void Setup()
        {
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            button = Tone("Tap", .075f, 520, 740);
            pass = Tone("Pass", .19f, 580, 1160);
            crash = Tone("Impact", .25f, 150, 35, .25f);
            combo = Tone("Chain completed", .24f, 740, 1480);
            ready = Tone("Charge ready", .31f, 660, 1980);
            destruction = Tone("Fracture", .19f, 290, 90, .24f);
            record = Tone("Personal best", .42f, 620, 1560);
            pulse = Tone("Discharge", .20f, 860, 210, .11f);
            move = Tone("Energy", .11f, 155, 240, .08f);
            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.playOnAwake = false;
            musicSource.loop = true;
            musicSource.volume = 0;
            musicSource.clip = musicLoop = Bed();
            resonanceSource=gameObject.AddComponent<AudioSource>();resonanceSource.playOnAwake=false;
            resonanceSource.loop=true;resonanceSource.volume=0;resonanceSource.clip=resonanceLoop=Resonance();
            flowNotes=new AudioClip[5];float[] tones={261.6256f,293.6648f,329.6276f,391.9954f,440f};for(int i=0;i<5;i++)flowNotes[i]=SoftNote(tones[i]);
            double start=AudioSettings.dspTime+.08;musicSource.PlayScheduled(start);resonanceSource.PlayScheduled(start);
        }

        public void Button() => Play(button, .35f);
        public void Pass()
        {
            if (Time.unscaledTime < nextPickup) return;
            nextPickup = Time.unscaledTime + .055f;
            Play(pass, .38f);
        }
        public void FlowLight(int chain)
        {if(flowNotes==null)return;Play(flowNotes[Mathf.Clamp((chain-1)/3,0,4)],.35f);}
        static AudioClip SoftNote(float frequency)
        {
            const int rate=22050;var samples=new float[(int)(rate*.48f)];
            for(int i=0;i<samples.Length;i++)
            {float t=i/(float)rate,fade=Mathf.Clamp01(t/.012f)*Mathf.Clamp01((.48f-t)/.05f);double a=2*Math.PI*frequency*t;
             samples[i]=fade*Mathf.Exp(-t*7)*(.34f*(float)Math.Sin(a)+.10f*(float)Math.Sin(a*2)+.025f*(float)Math.Sin(a*3));}
            var clip=AudioClip.Create("Afterlight / felt tone "+frequency,samples.Length,1,rate,false);clip.SetData(samples,0);return clip;
        }
        public void Combo() => Play(combo, .39f);
        public void Clean(bool linked) => Play(linked ? ready : combo, linked ? .29f : .24f);
        public void Tick(float dt, bool playing, bool blocked)
        {
            float target = Music && !blocked ? (playing ? .18f : .09f) : 0;
            musicSource.volume = Mathf.MoveTowards(musicSource.volume, target, dt * .45f);
            float layer=Music&&!blocked&&playing?(cleanStreak>=6?.15f:cleanStreak>=3?.08f:0):0;
            resonanceSource.volume=Mathf.MoveTowards(resonanceSource.volume,layer,dt*.15f);
        }
        public void ResetRunMusic()=>cleanStreak=0;
        public void ContactQuality(bool clean)=>cleanStreak=clean?Math.Min(12,cleanStreak+1):Math.Max(0,cleanStreak-2);
        public void Ready() => Play(ready, .32f);
        public void Destroyed() => Play(destruction, .45f);
        public void Record() => Play(record, .38f);
        public void Pulse() => Play(pulse, .51f);
        public void Crash()
        {
            Play(crash, .6f);
            if (Vibration) PlatformSupport.Haptic();
        }

        public void Movement(float verticalDelta)
        {
            if (!Sound || Mathf.Abs(verticalDelta) < .065f || Time.unscaledTime < nextMove) return;
            nextMove = Time.unscaledTime + .19f;
            Play(move, .17f);
        }

        public void Suspend() { source.Stop(); if (musicSource) musicSource.volume = 0; if(resonanceSource)resonanceSource.volume=0; }
        public void MuteEffects() => source.Stop();
        void Play(AudioClip clip, float gain)
        {
            if (Sound) source.PlayOneShot(clip, gain);
        }

        static AudioClip Tone(string title, float duration, float startHz, float endHz, float noise = 0)
        {
            const int rate = 22050;
            int length = Mathf.RoundToInt(duration * rate);
            var samples = new float[length];
            var random = new System.Random(14);
            float phase = 0;
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)length;
                float envelope = Mathf.Min(1, i / 85f) * (1 - t) * (1 - t);
                phase += Mathf.Lerp(startHz, endHz, t) * 2 * Mathf.PI / rate;
                float grit = ((float)random.NextDouble() * 2 - 1) * noise;
                samples[i] = envelope * (.56f * Mathf.Sin(phase) + .09f * Mathf.Sin(phase * 2) + grit);
            }
            var clip = AudioClip.Create(title, length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        static AudioClip Bed()
        {
            const int rate = 22050, seconds = 16;
            var samples = new float[rate * seconds];
            // A quiet, seamless pulse bed. It carries no timing requirement or hidden gameplay cue.
            float[] roots = { 130.8128f, 103.8262f, 116.5409f, 97.9989f };
            float[] notes = { 1, 1.4983f, 2, 2.3784f, 2, 1.4983f, 1.1892f, 1.4983f };
            double phase = 0, arpPhase = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)rate, chordTime = t % 4, beat = (t * 2) % 1;
                int chord = Mathf.Min(3, (int)(t / 4));
                phase += 2 * Math.PI * roots[chord] / rate;
                arpPhase += 2 * Math.PI * roots[chord] * notes[(int)(t * 2) % 8] / rate;
                float pad = Mathf.Sin(Mathf.PI * chordTime / 4);
                float envelope = Mathf.Min(1, beat * 30) * Mathf.Pow(1 - beat, 3) * pad;
                samples[i] = pad * .17f * (float)(Math.Sin(phase) + .35 * Math.Sin(phase * 1.4983)) +
                    envelope * .13f * (float)Math.Sin(arpPhase);
            }
            var clip = AudioClip.Create("Pulse Rush — Contact / original procedural bed", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        static AudioClip Resonance()
        {
            const int rate=22050;var samples=new float[rate*16];
            float[] roots={130.8128f,103.8262f,116.5409f,97.9989f};
            double phase=0;
            for(int i=0;i<samples.Length;i++)
            {
                float t=i/(float)rate;float chord=t%4,beat=(t*2)%1;
                phase+=2*Math.PI*roots[Mathf.Min(3,(int)(t/4))]*2/rate;
                float gate=Mathf.Sin(chord*Mathf.PI/4)*Mathf.Min(1,beat*25)*Mathf.Pow(1-beat,2);
                samples[i]=gate*.22f*(float)(Math.Sin(phase)+.3*Math.Sin(phase*1.5));
            }
            var clip=AudioClip.Create("Pulse Rush — Road / mastery layer",samples.Length,1,rate,false);clip.SetData(samples,0);return clip;
        }

        void OnDestroy()
        {
            if(flowNotes!=null)foreach(var clip in flowNotes)Destroy(clip);
            Destroy(button);
            Destroy(pass);
            Destroy(crash);
            Destroy(move);
            Destroy(pulse);
            Destroy(combo); Destroy(ready); Destroy(destruction); Destroy(record);
            Destroy(musicLoop);Destroy(resonanceLoop);
        }
    }
}
