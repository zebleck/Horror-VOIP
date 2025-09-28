using UnityEngine;
using Unity.Netcode;
using System.Collections;

[RequireComponent(typeof(AudioSource))]
public class NetworkAudioSync : NetworkBehaviour
{
    [Header("Voice Settings")]
    public KeyCode pushToTalkKey = KeyCode.V;
    public bool usePushToTalk = true;
    public float voiceActivationThreshold = 0.01f;
    
    [Header("Audio Settings")]
    public float maxVoiceDistance = 20f;
    public float minVoiceDistance = 1f;
    public AnimationCurve volumeFalloffCurve = AnimationCurve.EaseInOut(0, 1, 1, 0);
    
    [Header("Footstep Settings")]
    public AudioClip[] walkFootstepSounds;
    public AudioClip[] runFootstepSounds;
    public float walkStepInterval = 0.5f;
    public float runStepInterval = 0.3f;
    
    [Header("Audio Sources")]
    public AudioSource voiceAudioSource;
    public AudioSource footstepAudioSource;
    
    private NetworkFPSController playerController;
    private string microphoneName;
    private AudioClip micClip;
    private int lastSamplePosition = 0;
    private float[] audioBuffer = new float[1024];
    private bool isTransmitting = false;
    private float nextFootstepTime = 0f;
    
    private NetworkVariable<bool> networkIsTransmitting = new NetworkVariable<bool>();
    
    void Awake()
    {
        playerController = GetComponent<NetworkFPSController>();
        
        if (voiceAudioSource == null)
        {
            GameObject voiceObj = new GameObject("VoiceAudioSource");
            voiceObj.transform.parent = transform;
            voiceObj.transform.localPosition = Vector3.zero;
            voiceAudioSource = voiceObj.AddComponent<AudioSource>();
        }
        
        if (footstepAudioSource == null)
        {
            GameObject footstepObj = new GameObject("FootstepAudioSource");
            footstepObj.transform.parent = transform;
            footstepObj.transform.localPosition = Vector3.zero;
            footstepAudioSource = footstepObj.AddComponent<AudioSource>();
        }
        
        voiceAudioSource.spatialBlend = 1f;
        voiceAudioSource.rolloffMode = AudioRolloffMode.Custom;
        voiceAudioSource.maxDistance = maxVoiceDistance;
        voiceAudioSource.minDistance = minVoiceDistance;
        voiceAudioSource.dopplerLevel = 0f;
        
        footstepAudioSource.spatialBlend = 1f;
        footstepAudioSource.rolloffMode = AudioRolloffMode.Linear;
        footstepAudioSource.maxDistance = 15f;
        footstepAudioSource.minDistance = 0.5f;
    }
    
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        
        if (IsOwner)
        {
            InitializeMicrophone();
        }
    }
    
    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();
        
        if (IsOwner && Microphone.IsRecording(microphoneName))
        {
            Microphone.End(microphoneName);
        }
    }
    
    void InitializeMicrophone()
    {
        if (Microphone.devices.Length > 0)
        {
            microphoneName = Microphone.devices[0];
            micClip = Microphone.Start(microphoneName, true, 10, 44100);
            
            while (Microphone.GetPosition(microphoneName) <= 0) { }
            
            Debug.Log($"Microphone initialized: {microphoneName}");
        }
        else
        {
            Debug.LogWarning("No microphone detected!");
        }
    }
    
    void Update()
    {
        if (IsOwner)
        {
            HandleVoiceInput();
            HandleFootsteps();
        }
        else
        {
            UpdateRemoteAudioState();
        }
    }
    
    void HandleVoiceInput()
    {
        if (micClip == null) return;
        
        bool shouldTransmit = false;
        
        if (usePushToTalk)
        {
            shouldTransmit = Input.GetKey(pushToTalkKey);
        }
        else
        {
            int currentPosition = Microphone.GetPosition(microphoneName);
            if (currentPosition > 0 && currentPosition != lastSamplePosition)
            {
                int samplesToRead = currentPosition - lastSamplePosition;
                if (samplesToRead < 0) samplesToRead += micClip.samples;
                
                if (samplesToRead > audioBuffer.Length)
                {
                    audioBuffer = new float[samplesToRead];
                }
                
                micClip.GetData(audioBuffer, lastSamplePosition);
                
                float maxVolume = 0;
                for (int i = 0; i < samplesToRead; i++)
                {
                    float absValue = Mathf.Abs(audioBuffer[i]);
                    if (absValue > maxVolume)
                    {
                        maxVolume = absValue;
                    }
                }
                
                shouldTransmit = maxVolume > voiceActivationThreshold;
                lastSamplePosition = currentPosition;
            }
        }
        
        if (shouldTransmit != isTransmitting)
        {
            isTransmitting = shouldTransmit;
            SetTransmittingServerRpc(isTransmitting);
            
            if (isTransmitting)
            {
                StartTransmittingAudio();
            }
            else
            {
                StopTransmittingAudio();
            }
        }
        
        if (isTransmitting)
        {
            SendAudioData();
        }
    }
    
    void HandleFootsteps()
    {
        if (playerController == null) return;
        
        if (playerController.IsMoving() && Time.time >= nextFootstepTime)
        {
            bool isRunning = playerController.IsRunning();
            float stepInterval = isRunning ? runStepInterval : walkStepInterval;
            AudioClip[] footstepSounds = isRunning ? runFootstepSounds : walkFootstepSounds;
            
            if (footstepSounds != null && footstepSounds.Length > 0)
            {
                int randomIndex = Random.Range(0, footstepSounds.Length);
                PlayFootstepServerRpc(randomIndex, isRunning);
            }
            
            nextFootstepTime = Time.time + stepInterval;
        }
    }
    
    void StartTransmittingAudio()
    {
        Debug.Log("Starting voice transmission");
    }
    
    void StopTransmittingAudio()
    {
        Debug.Log("Stopping voice transmission");
    }
    
    void SendAudioData()
    {
        if (micClip == null) return;
        
        int currentPosition = Microphone.GetPosition(microphoneName);
        if (currentPosition > 0 && currentPosition != lastSamplePosition)
        {
            int samplesToRead = currentPosition - lastSamplePosition;
            if (samplesToRead < 0) samplesToRead += micClip.samples;
            
            if (samplesToRead > 0 && samplesToRead <= 4096)
            {
                float[] samples = new float[samplesToRead];
                micClip.GetData(samples, lastSamplePosition);
                
                SendAudioDataServerRpc(samples, samplesToRead);
            }
            
            lastSamplePosition = currentPosition;
        }
    }
    
    [ServerRpc]
    void SetTransmittingServerRpc(bool transmitting)
    {
        networkIsTransmitting.Value = transmitting;
        SetTransmittingClientRpc(transmitting);
    }
    
    [ClientRpc]
    void SetTransmittingClientRpc(bool transmitting)
    {
        if (!IsOwner)
        {
            UpdateRemoteAudioState();
        }
    }
    
    [ServerRpc]
    void SendAudioDataServerRpc(float[] audioData, int sampleCount)
    {
        BroadcastAudioDataClientRpc(audioData, sampleCount);
    }
    
    [ClientRpc]
    void BroadcastAudioDataClientRpc(float[] audioData, int sampleCount)
    {
        if (!IsOwner && voiceAudioSource != null)
        {
            if (voiceAudioSource.clip == null)
            {
                voiceAudioSource.clip = AudioClip.Create("RemoteVoice", 44100 * 10, 1, 44100, false);
                voiceAudioSource.loop = true;
                voiceAudioSource.Play();
            }
            
            voiceAudioSource.clip.SetData(audioData, 0);
        }
    }
    
    [ServerRpc]
    void PlayFootstepServerRpc(int soundIndex, bool isRunning)
    {
        PlayFootstepClientRpc(soundIndex, isRunning);
    }
    
    [ClientRpc]
    void PlayFootstepClientRpc(int soundIndex, bool isRunning)
    {
        AudioClip[] footstepSounds = isRunning ? runFootstepSounds : walkFootstepSounds;
        
        if (footstepSounds != null && soundIndex >= 0 && soundIndex < footstepSounds.Length)
        {
            footstepAudioSource.PlayOneShot(footstepSounds[soundIndex], isRunning ? 0.7f : 0.5f);
        }
    }
    
    void UpdateRemoteAudioState()
    {
        if (networkIsTransmitting.Value && !voiceAudioSource.isPlaying)
        {
            voiceAudioSource.Play();
        }
        else if (!networkIsTransmitting.Value && voiceAudioSource.isPlaying)
        {
            voiceAudioSource.Stop();
        }
    }
    
    void OnDrawGizmosSelected()
    {
        if (voiceAudioSource != null)
        {
            Gizmos.color = Color.blue;
            Gizmos.DrawWireSphere(transform.position, minVoiceDistance);
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, maxVoiceDistance);
        }
        
        if (footstepAudioSource != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, footstepAudioSource.maxDistance);
        }
    }
}