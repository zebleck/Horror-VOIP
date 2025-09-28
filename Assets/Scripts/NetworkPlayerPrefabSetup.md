# Network FPS Player Prefab Setup Guide

## Creating the Network Player Prefab

### 1. Create Player GameObject Structure
```
NetworkPlayer (Root GameObject)
├── CameraHolder (Empty GameObject at eye height ~1.6y)
│   └── PlayerCamera (Camera Component)
└── PlayerModel (Optional 3D model/capsule)
```

### 2. Required Components on Root GameObject

Add these components to the root NetworkPlayer GameObject:

1. **NetworkObject** (Unity Netcode)
   - Check "Synchronize Transform" if not using NetworkTransform

2. **NetworkFPSController** (Custom Script)
   - Set Camera Holder reference
   - Configure movement speeds
   - Set mouse sensitivity

3. **NetworkAudioSync** (Custom Script)  
   - Configure voice settings
   - Add footstep audio clips
   - Set distance settings

4. **Rigidbody**
   - Mass: 1
   - Drag: 0
   - Angular Drag: 5
   - Use Gravity: Yes
   - Is Kinematic: No
   - Interpolate: Interpolate
   - Collision Detection: Continuous

5. **Capsule Collider**
   - Height: 2
   - Radius: 0.5
   - Center: (0, 1, 0)

6. **NetworkTransform** (Optional but recommended)
   - Sync Position: Yes
   - Sync Rotation: Yes
   - Sync Scale: No
   - Interpolate: Yes

### 3. Camera Setup

On the PlayerCamera GameObject:
- Camera Component
- Audio Listener Component
- Tag: MainCamera

### 4. Audio Setup

The NetworkAudioSync will create audio sources automatically, but you can pre-configure:
- Voice AudioSource (3D spatial, custom rolloff)
- Footstep AudioSource (3D spatial, linear rolloff)

### 5. Save as Prefab

1. Drag the configured NetworkPlayer to your Prefabs folder
2. Register in NetworkManager:
   - Add to "Player Prefab" field
   - Or add to "Network Prefabs List"

## Scene Setup

### 1. Network Manager Setup
```
NetworkManager GameObject
├── NetworkManager Component
│   ├── Player Prefab: [Your NetworkPlayer Prefab]
│   └── Network Transport: Unity Transport
└── Unity Transport Component
```

### 2. Relay Setup
Add your RelayQuickstart script to handle:
- Unity Services initialization
- Authentication
- Relay allocation
- Join codes

### 3. Player Spawner Setup
```
GameManager GameObject
└── NetworkPlayerSpawner Component
    ├── Network Player Prefab: [Your NetworkPlayer Prefab]
    └── Spawn Points: [Array of Transform positions]
```

### 4. Create Spawn Points
```
SpawnPoints (Empty GameObject)
├── SpawnPoint1 (Position: 0, 1, 0)
├── SpawnPoint2 (Position: 5, 1, 0)
├── SpawnPoint3 (Position: -5, 1, 0)
└── SpawnPoint4 (Position: 0, 1, 5)
```

## Testing Instructions

### Host Setup
1. Run the scene
2. Call `RelayQuickstart.StartHost()`
3. Note the JOIN CODE in console

### Client Setup
1. Run another instance
2. Call `RelayQuickstart.StartClient(joinCode)`
3. Enter the join code from host

## Common Issues & Solutions

### Player doesn't spawn
- Check NetworkManager has Player Prefab assigned
- Ensure NetworkPlayerSpawner is in scene
- Verify prefab has NetworkObject component

### No movement sync
- Check ServerRpc permissions
- Verify IsOwner checks
- Ensure NetworkTransform is configured

### No audio
- Check microphone permissions
- Verify AudioListener is only on local player
- Test with push-to-talk first

### Camera issues
- Ensure only local player camera is enabled
- Check Cursor.lockState for mouse look
- Verify camera is child of CameraHolder

## Optimization Tips

1. **Network Settings**
   - Adjust send rate (15-30 Hz typical)
   - Use interpolation for smooth movement
   - Consider using NetworkTransform for automatic sync

2. **Audio Optimization**
   - Compress voice data before sending
   - Use voice activation threshold
   - Implement audio occlusion for realism

3. **Performance**
   - LOD for player models
   - Culling for distant players
   - Batch RPC calls when possible