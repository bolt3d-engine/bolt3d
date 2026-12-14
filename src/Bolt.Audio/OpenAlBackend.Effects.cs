using Silk.NET.OpenAL.Extensions.Creative;

namespace Bolt.Audio;

/// <summary>
/// Filters and the world reverb, through OpenAL Soft's EFX extension. Nothing is made until a program uses them: two
/// filter objects (their settings are copied into a source each time they are put on it) and one effect slot on send 0
/// of every source for the reverb. EFX's filters have no cutoff frequency: they turn down everything above 5000 Hz
/// (below 250 Hz) by a gain, gently sloping, so an amount 0..1 is a gain of 1 down to 0.01.
/// </summary>
internal sealed unsafe partial class OpenAlBackend
{
    /// <summary>ALC_MAX_AUXILIARY_SENDS: asked for when the context is made.</summary>
    private const int MaxAuxiliarySends = 0x20003;
    private const int Sends = 4;

    private EffectExtension? _efx;
    private uint _directFilter, _sendFilter, _reverbSlot, _reverbEffect;
    private string _reverb = "";
    private float _reverbMix = -1;

    public bool HasEffects => _efx is not null;

    public void SetEffects(int source, float lowPass, float highPass, float reverb)
    {
        var s = _sources[source];
        (s.LowPass, s.HighPass, s.Reverb) = (lowPass, highPass, reverb);
        ApplyEffects(s);
    }

    public void SetReverb(string preset, float mix)
    {
        if (_efx is not { } efx) return;
        if (_reverbSlot == 0)
        {
            if (preset.Length == 0) return;
            MakeReverb(efx);
            foreach (var source in _sources) ApplyEffects(source);
        }
        if (preset != _reverb)
        {
            _reverb = preset;
            if (preset.Length > 0) Load(efx, _reverbEffect, Preset(preset));
            // The slot copies the effect's settings: it is put on again whenever they change.
            efx.SetAuxiliaryEffectSlotProperty(_reverbSlot, EffectSlotInteger.Effect,
                preset.Length > 0 ? (int)_reverbEffect : 0);
        }
        if (mix != _reverbMix)
        {
            _reverbMix = mix;
            efx.SetAuxiliaryEffectSlotProperty(_reverbSlot, EffectSlotFloat.Gain, mix);
        }
    }

    /// <summary>The effect and the slot it sounds in: both, or (on a failure) neither.</summary>
    private void MakeReverb(EffectExtension efx)
    {
        _al.GetError();
        var effect = efx.GenEffect();
        if (_al.GetError() != Silk.NET.OpenAL.AudioError.NoError) throw new InvalidOperationException("no effect");
        efx.SetEffectProperty(effect, EffectInteger.EffectType, (int)EffectType.EaxReverb);
        var slot = efx.GenAuxiliaryEffectSlot();
        if (_al.GetError() != Silk.NET.OpenAL.AudioError.NoError)
        {
            efx.DeleteEffect(effect);
            throw new InvalidOperationException("no effect slot");
        }
        (_reverbEffect, _reverbSlot) = (effect, slot);
    }

    /// <summary>A reused source forgets the last channel's filters and takes the new one's reverb send.</summary>
    private void StartEffects(SourceInfo s, float reverb)
    {
        (s.LowPass, s.HighPass, s.Reverb) = (0, 0, reverb);
        ApplyEffects(s);
    }

    private void ApplyEffects(SourceInfo s)
    {
        if (_efx is not { } efx) return;
        var muffled = s.LowPass > 0 || s.HighPass > 0;
        // A program that uses no effects makes no call here.
        if (!muffled && !s.Filtered && _reverbSlot == 0) return;
        s.Filtered = muffled;
        var direct = muffled ? Filter(efx, ref _directFilter, 1, s.LowPass, s.HighPass) : 0;
        efx.SetSourceProperty(s.Id, EFXSourceInteger.DirectFilter, (int)direct);
        if (_reverbSlot == 0) return;
        if (s.Reverb <= 0)
        {
            efx.SetSourceProperty(s.Id, EFXSourceInteger3.AuxiliarySendFilter, 0, 0, 0);
            return;
        }
        var send = muffled || s.Reverb < 1 ? Filter(efx, ref _sendFilter, s.Reverb, s.LowPass, s.HighPass) : 0;
        efx.SetSourceProperty(s.Id, EFXSourceInteger3.AuxiliarySendFilter, (int)_reverbSlot, 0, (int)send);
    }

    /// <summary>Sets the filter (made the first time) for these amounts and gives its id.</summary>
    private static uint Filter(EffectExtension efx, ref uint filter, float gain, float lowPass, float highPass)
    {
        if (filter == 0) filter = efx.GenFilter();
        float high = MathF.Pow(10, -2 * lowPass), low = MathF.Pow(10, -2 * highPass);
        if (highPass <= 0)
        {
            efx.SetFilterProperty(filter, FilterInteger.FilterType, (int)FilterType.Lowpass);
            efx.SetFilterProperty(filter, FilterFloat.LowpassGain, gain);
            efx.SetFilterProperty(filter, FilterFloat.LowpassGainHF, high);
        }
        else if (lowPass <= 0)
        {
            efx.SetFilterProperty(filter, FilterInteger.FilterType, (int)FilterType.Highpass);
            efx.SetFilterProperty(filter, FilterFloat.HighpassGain, gain);
            efx.SetFilterProperty(filter, FilterFloat.HighpassGainLF, low);
        }
        else
        {
            efx.SetFilterProperty(filter, FilterInteger.FilterType, (int)FilterType.Bandpass);
            efx.SetFilterProperty(filter, FilterFloat.BandpassGain, gain);
            efx.SetFilterProperty(filter, FilterFloat.BandpassGainLF, low);
            efx.SetFilterProperty(filter, FilterFloat.BandpassGainHF, high);
        }
        return filter;
    }

    private static void Load(EffectExtension efx, uint effect, ReverbProperties p)
    {
        void Set(EffectFloat name, float value) => efx.SetEffectProperty(effect, name, value);
        Set(EffectFloat.EaxReverbDensity, p.Density);
        Set(EffectFloat.EaxReverbDiffusion, p.Diffusion);
        Set(EffectFloat.EaxReverbGain, p.Gain);
        Set(EffectFloat.EaxReverbGainHF, p.GainHF);
        Set(EffectFloat.EaxReverbGainLF, p.GainLF);
        Set(EffectFloat.EaxReverbDecayTime, p.DecayTime);
        Set(EffectFloat.EaxReverbDecayHFRatio, p.DecayHFRatio);
        Set(EffectFloat.EaxReverbDecayLFRatio, p.DecayLFRatio);
        Set(EffectFloat.EaxReverbReflectionsGain, p.ReflectionsGain);
        Set(EffectFloat.EaxReverbReflectionsDelay, p.ReflectionsDelay);
        Set(EffectFloat.EaxReverbLateReverbGain, p.LateReverbGain);
        Set(EffectFloat.EaxReverbLateReverbDelay, p.LateReverbDelay);
        Set(EffectFloat.EaxReverbEchoTime, p.EchoTime);
        Set(EffectFloat.EaxReverbEchoDepth, p.EchoDepth);
        Set(EffectFloat.EaxReverbModulationTime, p.ModulationTime);
        Set(EffectFloat.EaxReverbModulationDepth, p.ModulationDepth);
        Set(EffectFloat.EaxReverbAirAbsorptionGainHF, p.AirAbsorptionGainHF);
        Set(EffectFloat.EaxReverbHFReference, p.HFReference);
        Set(EffectFloat.EaxReverbLFReference, p.LFReference);
        Set(EffectFloat.EaxReverbRoomRolloffFactor, p.RoomRolloffFactor);
        var reflections = p.ReflectionsPan;
        var late = p.LateReverbPan;
        efx.SetEffectProperty(effect, EffectVector3.EaxReverbReflectionsPan, in reflections);
        efx.SetEffectProperty(effect, EffectVector3.EaxReverbLateReverbPan, in late);
        efx.SetEffectProperty(effect, EffectInteger.EaxReverbDecayHFLimit, p.DecayHFLimit);
    }

    /// <summary>The settings of a name from <see cref="ReverbNames.All"/> (spelled out, not looked up by reflection, so
    /// that a trimmed program keeps them).</summary>
    private static ReverbProperties Preset(string name) => name switch
    {
        "paddedcell" => ReverbPresets.PaddedCell,
        "room" => ReverbPresets.Room,
        "bathroom" => ReverbPresets.Bathroom,
        "livingroom" => ReverbPresets.LivingRoom,
        "stoneroom" => ReverbPresets.StoneRoom,
        "auditorium" => ReverbPresets.Auditorium,
        "concerthall" => ReverbPresets.ConcertHall,
        "cave" => ReverbPresets.Cave,
        "arena" => ReverbPresets.Arena,
        "hangar" => ReverbPresets.Hangar,
        "carpetedhallway" => ReverbPresets.CarpetedHallway,
        "hallway" => ReverbPresets.Hallway,
        "stonecorridor" => ReverbPresets.StoneCorridor,
        "alley" => ReverbPresets.Alley,
        "forest" => ReverbPresets.Forest,
        "city" => ReverbPresets.City,
        "mountains" => ReverbPresets.Mountains,
        "quarry" => ReverbPresets.Quarry,
        "plain" => ReverbPresets.Plain,
        "parkinglot" => ReverbPresets.ParkingLot,
        "sewerpipe" => ReverbPresets.Sewerpipe,
        "underwater" => ReverbPresets.Underwater,
        "drugged" => ReverbPresets.Drugged,
        "dizzy" => ReverbPresets.Dizzy,
        "psychotic" => ReverbPresets.Psychotic,
        _ => ReverbPresets.Generic,
    };

    private void DisposeEffects()
    {
        if (_efx is not { } efx) return;
        if (_reverbSlot != 0)
        {
            efx.DeleteAuxiliaryEffectSlot(_reverbSlot);
            efx.DeleteEffect(_reverbEffect);
        }
        if (_directFilter != 0) efx.DeleteFilter(_directFilter);
        if (_sendFilter != 0) efx.DeleteFilter(_sendFilter);
        // The extension itself is not disposed: it was built on AL's own native context, and disposing it would let go
        // of the OpenAL library a second time, under any other backend still using it.
    }
}
