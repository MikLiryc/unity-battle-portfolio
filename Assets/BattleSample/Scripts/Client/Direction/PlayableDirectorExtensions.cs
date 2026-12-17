using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

public static class PlayableDirectorExtensions
{
    // 프리팹은 씬 오브젝트를 참조할 수 없기 때문에 생성 후에 연결
    public static void BindSignalReceiver(this PlayableDirector playableDirector, SignalReceiver signalReceiver)
    {
        var timelineAsset = playableDirector.playableAsset as TimelineAsset;
        if (timelineAsset == null)
        {
            return;
        }

        foreach (var track in timelineAsset.GetOutputTracks())
        {
            if (track is SignalTrack)
            {
                playableDirector.SetGenericBinding(track, signalReceiver);
            }
        }
    }

    public static void BindAnimator(this PlayableDirector playableDirector, string trackName, Animator animator)
    {
        var timelineAsset = playableDirector.playableAsset as TimelineAsset;
        if (timelineAsset == null)
        {
            return;
        }

        foreach (var track in timelineAsset.GetOutputTracks())
        {
            if (track is AnimationTrack && track.name == trackName)
            {
                playableDirector.SetGenericBinding(track, animator);
            }
        }
    }
}
