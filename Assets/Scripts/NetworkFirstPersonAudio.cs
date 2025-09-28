using UnityEngine;
using Unity.Netcode;
using System.Linq;

public class NetworkFirstPersonAudio : NetworkBehaviour
{
    [Header("Controller Reference")]
    public NetworkFPSControllerAdvanced playerController;
    
    [Header("Voice Chat Settings")]
    public KeyCode pushToTalkKey = KeyCode.V;
    public bool usePushToTalk = true;
    public float voiceActivationThreshold = 0.01f;
    public float maxVoiceDistance = 20f;
    public float minVoiceDistance = 1f;
    
    [Header("Movement Audio")]
    public AudioClip[] walkStepClips;
    public AudioClip[] runStepClips;
    public AudioClip[] crouchStepClips;
    public float walkStepInterval = 0.5f;
    public float runStepInterval = 0.3f;
    public float crouchStepInterval = 0.7f;
    
    [Header("Jump & Landing Audio")]
    public AudioClip[] jumpClips;
    public AudioClip[] landingClips;
    public AudioClip[] landingHardClips;
    public float hardLandingVelocity = 10f;
    
    [Header("Crouch Audio")]
    public AudioClip[] crouchStartClips;
    public AudioClip[] crouchEndClips;
    
    [Header("Audio Sources")]
    public AudioSource voiceAudioSource;
    public AudioSource stepAudioSource;
    public AudioSource jumpLandAudioSource;
    public AudioSource crouchAudioSource;

    [Header("Debug Settings")]
    public bool enableLocalPlayback = false;  // For debugging - hear your own voice
    public AudioSource localVoiceMonitor;  // Local playback for testing

    [Header("Audio Settings")]
    public float stepVolumeMultiplier = 0.5f;
    public float jumpVolumeMultiplier = 0.7f;
    public float crouchVolumeMultiplier = 0.4f;
    public AnimationCurve volumeFalloffCurve = AnimationCurve.EaseInOut(0, 1, 1, 0);
    
    private string microphoneName;
    private AudioClip micClip;
    private int lastSamplePosition = 0;
    private float[] audioBuffer = new float[1024];
    private bool isTransmitting = false;
    private float nextStepTime = 0f;
    private float lastYVelocity = 0f;
    private bool wasGrounded = true;
    private bool wasMoving = false;
    private Rigidbody parentRigidbody;
    private NetworkObject parentNetworkObject;

    // Real-time monitoring buffer
    private float[] realtimeBuffer = new float[512];
    
    private NetworkVariable<bool> networkIsTransmitting = new NetworkVariable<bool>();
    
    void Reset()
    {
        playerController = GetComponentInParent<NetworkFPSControllerAdvanced>();
    }
    
    void Awake()
    {
        if (playerController == null)
        {
            playerController = GetComponentInParent<NetworkFPSControllerAdvanced>();
        }
        
        if (playerController != null)
        {
            parentRigidbody = playerController.GetComponent<Rigidbody>();
            parentNetworkObject = playerController.GetComponent<NetworkObject>();
        }
        
        SetupAudioSources();
    }
    
    void SetupAudioSources()
    {
        if (voiceAudioSource == null)
        {
            GameObject voiceObj = new GameObject("VoiceAudioSource");
            voiceObj.transform.parent = transform;
            voiceObj.transform.localPosition = Vector3.zero;
            voiceAudioSource = voiceObj.AddComponent<AudioSource>();
        }
        
        if (stepAudioSource == null)
        {
            GameObject stepObj = new GameObject("StepAudioSource");
            stepObj.transform.parent = transform;
            stepObj.transform.localPosition = new Vector3(0, 0.1f, 0);
            stepAudioSource = stepObj.AddComponent<AudioSource>();
        }
        
        if (jumpLandAudioSource == null)
        {
            GameObject jumpLandObj = new GameObject("JumpLandAudioSource");
            jumpLandObj.transform.parent = transform;
            jumpLandObj.transform.localPosition = Vector3.zero;
            jumpLandAudioSource = jumpLandObj.AddComponent<AudioSource>();
        }
        
        if (crouchAudioSource == null)
        {
            GameObject crouchObj = new GameObject("CrouchAudioSource");
            crouchObj.transform.parent = transform;
            crouchObj.transform.localPosition = Vector3.zero;
            crouchAudioSource = crouchObj.AddComponent<AudioSource>();
        }
        
        // Configure voice for 3D spatial audio
        voiceAudioSource.spatialBlend = 1f;  // 3D sound
        voiceAudioSource.rolloffMode = AudioRolloffMode.Linear;  // Changed to Linear for testing
        voiceAudioSource.maxDistance = maxVoiceDistance;
        voiceAudioSource.minDistance = minVoiceDistance;
        voiceAudioSource.dopplerLevel = 0f;
        voiceAudioSource.priority = 0;
        voiceAudioSource.volume = 1f;  // Full volume for testing
        voiceAudioSource.playOnAwake = false;

        // Setup local voice monitor for debugging
        if (localVoiceMonitor == null && enableLocalPlayback)
        {
            GameObject monitorObj = new GameObject("LocalVoiceMonitor");
            monitorObj.transform.parent = transform;
            monitorObj.transform.localPosition = Vector3.zero;
            localVoiceMonitor = monitorObj.AddComponent<AudioSource>();
            localVoiceMonitor.spatialBlend = 0f;  // 2D sound for local playback
            localVoiceMonitor.volume = 0.5f;  // Increased volume for testing
            localVoiceMonitor.playOnAwake = false;
            localVoiceMonitor.loop = false;
            localVoiceMonitor.priority = 128;  // Normal priority
        }

        ConfigureMovementAudioSource(stepAudioSource);
        ConfigureMovementAudioSource(jumpLandAudioSource);
        ConfigureMovementAudioSource(crouchAudioSource);
    }
    
    void ConfigureMovementAudioSource(AudioSource source)
    {
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.maxDistance = 15f;
        source.minDistance = 0.5f;
        source.playOnAwake = false;
        source.dopplerLevel = 0.5f;
    }
    
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        
        if (IsOwner)
        {
            InitializeMicrophone();
            SubscribeToControllerEvents();
        }
    }
    
    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();
        
        if (IsOwner)
        {
            if (Microphone.IsRecording(microphoneName))
            {
                Microphone.End(microphoneName);
            }
            UnsubscribeFromControllerEvents();
        }
    }
    
    void SubscribeToControllerEvents()
    {
        if (playerController != null)
        {
            playerController.OnJumped += OnPlayerJumped;
            playerController.OnLanded += OnPlayerLanded;
            playerController.OnCrouchStart += OnPlayerCrouchStart;
            playerController.OnCrouchEnd += OnPlayerCrouchEnd;
        }
    }
    
    void UnsubscribeFromControllerEvents()
    {
        if (playerController != null)
        {
            playerController.OnJumped -= OnPlayerJumped;
            playerController.OnLanded -= OnPlayerLanded;
            playerController.OnCrouchStart -= OnPlayerCrouchStart;
            playerController.OnCrouchEnd -= OnPlayerCrouchEnd;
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
            CheckLanding();
        }
        else
        {
            UpdateRemoteAudioState();
        }
    }
    
    void FixedUpdate()
    {
        if (IsOwner && parentRigidbody != null)
        {
            lastYVelocity = parentRigidbody.velocity.y;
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
                lastSamplePosition = Microphone.GetPosition(microphoneName);  // Reset position to avoid old audio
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

        bool isMoving = playerController.IsMoving();

        // Stop footstep audio if not moving
        if (!isMoving && stepAudioSource != null && stepAudioSource.isPlaying)
        {
            StopFootstepsServerRpc();
        }

        // Reset timer when starting to move after being stopped
        if (isMoving && !wasMoving)
        {
            nextStepTime = Time.time;
        }

        wasMoving = isMoving;

        // Update volume continuously based on current movement state
        if (isMoving && stepAudioSource != null)
        {
            bool isRunning = playerController.IsRunning();
            bool isCrouching = playerController.IsCrouching();

            float volume = stepVolumeMultiplier;
            if (isRunning) volume *= 1.2f;
            if (isCrouching) volume *= 0.6f;

            stepAudioSource.volume = volume;
        }

        if (isMoving && playerController.IsGrounded() && Time.time >= nextStepTime)
        {
            bool isRunning = playerController.IsRunning();
            bool isCrouching = playerController.IsCrouching();
            
            float stepInterval;
            AudioClip[] clips;
            
            if (isCrouching)
            {
                stepInterval = crouchStepInterval;
                clips = crouchStepClips;
            }
            else if (isRunning)
            {
                stepInterval = runStepInterval;
                clips = runStepClips;
            }
            else
            {
                stepInterval = walkStepInterval;
                clips = walkStepClips;
            }
            
            if (clips != null && clips.Length > 0)
            {
                int clipIndex = Random.Range(0, clips.Length);
                PlayFootstepServerRpc(clipIndex, isRunning, isCrouching);

                // Adjust step interval based on clip length to prevent overlap
                float clipLength = clips[clipIndex].length;
                float adjustedInterval = Mathf.Max(stepInterval, clipLength * 0.8f);
                nextStepTime = Time.time + adjustedInterval;
            }
            else
            {
                nextStepTime = Time.time + stepInterval;
            }
        }
    }
    
    void CheckLanding()
    {
        bool isGrounded = playerController.IsGrounded();
        
        if (!wasGrounded && isGrounded && lastYVelocity < -2f)
        {
            bool isHardLanding = Mathf.Abs(lastYVelocity) >= hardLandingVelocity;
            PlayLandingAudioServerRpc(isHardLanding);
        }
        
        wasGrounded = isGrounded;
    }
    
    void OnPlayerJumped()
    {
        if (jumpClips != null && jumpClips.Length > 0)
        {
            int clipIndex = Random.Range(0, jumpClips.Length);
            PlayJumpAudioServerRpc(clipIndex);
        }
    }
    
    void OnPlayerLanded()
    {
        // Already handled in CheckLanding with velocity check
    }
    
    void OnPlayerCrouchStart()
    {
        if (crouchStartClips != null && crouchStartClips.Length > 0)
        {
            int clipIndex = Random.Range(0, crouchStartClips.Length);
            PlayCrouchAudioServerRpc(clipIndex, true);
        }
    }
    
    void OnPlayerCrouchEnd()
    {
        if (crouchEndClips != null && crouchEndClips.Length > 0)
        {
            int clipIndex = Random.Range(0, crouchEndClips.Length);
            PlayCrouchAudioServerRpc(clipIndex, false);
        }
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

                // Local playback for debugging
                if (enableLocalPlayback && localVoiceMonitor != null)
                {
                    // Create a properly sized clip for the actual samples
                    AudioClip tempClip = AudioClip.Create("Monitor", samplesToRead, 1, 44100, false);
                    tempClip.SetData(samples, 0);

                    // Stop any previous playback to avoid overlapping
                    if (localVoiceMonitor.isPlaying)
                    {
                        localVoiceMonitor.Stop();
                    }

                    localVoiceMonitor.clip = tempClip;
                    localVoiceMonitor.Play();

                    // Additional debug info
                    Debug.Log($"Playing local monitor: {samplesToRead} samples, isPlaying: {localVoiceMonitor.isPlaying}, volume: {localVoiceMonitor.volume}, mute: {localVoiceMonitor.mute}");

                    // Check if there's an AudioListener
                    if (FindFirstObjectByType<AudioListener>() == null)
                    {
                        Debug.LogError("No AudioListener found in scene! Audio won't be heard!");
                    }
                }

                SendAudioDataServerRpc(samples, samplesToRead);

                // Debug: Show audio level
                float maxLevel = 0f;
                for (int i = 0; i < samplesToRead; i++)
                {
                    maxLevel = Mathf.Max(maxLevel, Mathf.Abs(samples[i]));
                }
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
        BroadcastAudioDataClientRpc(audioData, sampleCount, OwnerClientId);
    }

    [ClientRpc]
    void BroadcastAudioDataClientRpc(float[] audioData, int sampleCount, ulong senderId)
    {
        if (!IsOwner && voiceAudioSource != null)
        {
            // Create a properly-sized clip for each audio chunk
            AudioClip remoteClip = AudioClip.Create("RemoteVoice", sampleCount, 1, 44100, false);
            remoteClip.SetData(audioData, 0);

            // Stop previous playback to avoid overlap
            if (voiceAudioSource.isPlaying)
            {
                voiceAudioSource.Stop();
            }

            voiceAudioSource.clip = remoteClip;
            voiceAudioSource.Play();

            // Check audio levels
            float maxLevel = 0f;
            for (int i = 0; i < Mathf.Min(audioData.Length, 100); i++)
            {
                maxLevel = Mathf.Max(maxLevel, Mathf.Abs(audioData[i]));
            }
        }
    }
    
    [ServerRpc]
    void PlayFootstepServerRpc(int clipIndex, bool isRunning, bool isCrouching)
    {
        PlayFootstepClientRpc(clipIndex, isRunning, isCrouching);
    }

    [ServerRpc]
    void StopFootstepsServerRpc()
    {
        StopFootstepsClientRpc();
    }

    [ClientRpc]
    void StopFootstepsClientRpc()
    {
        if (stepAudioSource != null && stepAudioSource.isPlaying)
        {
            stepAudioSource.Stop();
        }
    }
    
    [ClientRpc]
    void PlayFootstepClientRpc(int clipIndex, bool isRunning, bool isCrouching)
    {
        AudioClip[] clips = isCrouching ? crouchStepClips : (isRunning ? runStepClips : walkStepClips);

        if (clips != null && clipIndex >= 0 && clipIndex < clips.Length && stepAudioSource != null)
        {
            float volume = stepVolumeMultiplier;
            if (isRunning) volume *= 1.2f;
            if (isCrouching) volume *= 0.6f;

            // Update the AudioSource volume for real-time changes
            stepAudioSource.volume = volume;
            stepAudioSource.PlayOneShot(clips[clipIndex], volume);
        }
    }
    
    [ServerRpc]
    void PlayJumpAudioServerRpc(int clipIndex)
    {
        PlayJumpAudioClientRpc(clipIndex);
    }
    
    [ClientRpc]
    void PlayJumpAudioClientRpc(int clipIndex)
    {
        if (jumpClips != null && clipIndex >= 0 && clipIndex < jumpClips.Length && jumpLandAudioSource != null)
        {
            jumpLandAudioSource.PlayOneShot(jumpClips[clipIndex], jumpVolumeMultiplier);
        }
    }
    
    [ServerRpc]
    void PlayLandingAudioServerRpc(bool isHardLanding)
    {
        PlayLandingAudioClientRpc(isHardLanding);
    }
    
    [ClientRpc]
    void PlayLandingAudioClientRpc(bool isHardLanding)
    {
        AudioClip[] clips = isHardLanding ? landingHardClips : landingClips;
        
        if (clips != null && clips.Length > 0 && jumpLandAudioSource != null)
        {
            int clipIndex = Random.Range(0, clips.Length);
            float volume = isHardLanding ? jumpVolumeMultiplier * 1.5f : jumpVolumeMultiplier;
            jumpLandAudioSource.PlayOneShot(clips[clipIndex], volume);
        }
    }
    
    [ServerRpc]
    void PlayCrouchAudioServerRpc(int clipIndex, bool isStart)
    {
        PlayCrouchAudioClientRpc(clipIndex, isStart);
    }
    
    [ClientRpc]
    void PlayCrouchAudioClientRpc(int clipIndex, bool isStart)
    {
        AudioClip[] clips = isStart ? crouchStartClips : crouchEndClips;
        
        if (clips != null && clipIndex >= 0 && clipIndex < clips.Length && crouchAudioSource != null)
        {
            crouchAudioSource.PlayOneShot(clips[clipIndex], crouchVolumeMultiplier);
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
        
        if (stepAudioSource != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position + Vector3.down * 0.5f, stepAudioSource.maxDistance);
        }
    }
}