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
    private bool wasCrouching = false;
    private Rigidbody parentRigidbody;
    private NetworkObject parentNetworkObject;
    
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
        
        voiceAudioSource.spatialBlend = 1f;
        voiceAudioSource.rolloffMode = AudioRolloffMode.Custom;
        voiceAudioSource.maxDistance = maxVoiceDistance;
        voiceAudioSource.minDistance = minVoiceDistance;
        voiceAudioSource.dopplerLevel = 0f;
        voiceAudioSource.priority = 0;
        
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
                Debug.Log("Starting voice transmission");
            }
            else
            {
                Debug.Log("Stopping voice transmission");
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
        
        if (playerController.IsMoving() && playerController.IsGrounded() && Time.time >= nextStepTime)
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
            }
            
            nextStepTime = Time.time + stepInterval;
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
    void PlayFootstepServerRpc(int clipIndex, bool isRunning, bool isCrouching)
    {
        PlayFootstepClientRpc(clipIndex, isRunning, isCrouching);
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