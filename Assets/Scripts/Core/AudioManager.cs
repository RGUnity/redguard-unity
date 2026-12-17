using UnityEngine;

public class AudioManager : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    public void StartMusic(int trackNumber)
    {
        var audioReader = gameObject.AddComponent<CDAudioUnityReader>();
        audioReader.SelectDiscTrackAndPlay(trackNumber);
    }

    public void StopMusic()
    {
        
    }
}
