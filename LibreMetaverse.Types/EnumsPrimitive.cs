/*
 * Copyright (c) 2006-2016, openmetaverse.co
 * All rights reserved.
 *
 * - Redistribution and use in source and binary forms, with or without 
 *   modification, are permitted provided that the following conditions are met:
 *
 * - Redistributions of source code must retain the above copyright notice, this
 *   list of conditions and the following disclaimer.
 * - Neither the name of the openmetaverse.co nor the names 
 *   of its contributors may be used to endorse or promote products derived from
 *   this software without specific prior written permission.
 *
 * THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS" 
 * AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE 
 * IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE 
 * ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT OWNER OR CONTRIBUTORS BE 
 * LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR 
 * CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF 
 * SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS 
 * INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN 
 * CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) 
 * ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE 
 * POSSIBILITY OF SUCH DAMAGE.
 */

using System;

namespace LibreMetaverse
{
    /// <summary>
    /// Identifier code for primitive types
    /// </summary>
    public enum PCode : byte
    {
        /// <summary>None</summary>
        None = 0,
        /// <summary>A Primitive</summary>
        Prim = 9,
        /// <summary>A Avatar</summary>
        Avatar = 47,
        /// <summary>Linden grass</summary>
        Grass = 95,
        /// <summary>Linden tree</summary>
        NewTree = 111,
        /// <summary>A primitive that acts as the source for a particle stream</summary>
        ParticleSystem = 143,
        /// <summary>A Linden tree</summary>
        Tree = 255
    }

    /// <summary>
    /// Primary parameters for primitives such as Physics Enabled or Phantom
    /// </summary>
    [Flags]
    public enum PrimFlags : uint
    {
        /// <summary>Deprecated</summary>
        None = 0,
        /// <summary>Whether physics are enabled for this object</summary>
        Physics = 0x00000001,
        /// <summary>Whether this object was selected when it was created</summary>
        CreateSelected = 0x00000002,
        /// <summary>Whether this object can be modified</summary>
        ObjectModify = 0x00000004,
        /// <summary>Whether this object can be copied</summary>
        ObjectCopy = 0x00000008,
        /// <summary>Whether this object's ownership can be transferred to anyone</summary>
        ObjectAnyOwner = 0x00000010,
        /// <summary>Whether you are the current owner of this object</summary>
        ObjectYouOwner = 0x00000020,
        /// <summary>Whether this object contains one or more scripts</summary>
        Scripted = 0x00000040,
        /// <summary>Whether this object contains an active touch script</summary>
        Touch = 0x00000080,
        /// <summary>Whether this object can be moved</summary>
        ObjectMove = 0x00000100,
        /// <summary>Whether this object can receive payments</summary>
        Money = 0x00000200,
        /// <summary>Whether this object is phantom (no collisions)</summary>
        Phantom = 0x00000400,
        /// <summary>Whether this object's contents are empty</summary>
        InventoryEmpty = 0x00000800,
        /// <summary>Historically marked a hinge joint connection (the feature was removed early
        /// in Second Life's history); the viewer now uses this bit for whether the object affects
        /// the pathfinding navmesh — see <see cref="AffectsNavmesh"/></summary>
        JointHinge = 0x00001000,
        /// <summary>Whether this object affects the pathfinding navmesh (the viewer's
        /// FLAGS_AFFECTS_NAVMESH); shares its bit with the historical, removed
        /// <see cref="JointHinge"/></summary>
        AffectsNavmesh = 0x00001000,
        /// <summary>Historically marked a point-to-point joint connection (the feature was removed
        /// early in Second Life's history); the viewer now uses this bit for whether the object is
        /// a pathfinding character — see <see cref="Character"/></summary>
        JointP2P = 0x00002000,
        /// <summary>Whether this object is a pathfinding character (the viewer's FLAGS_CHARACTER);
        /// shares its bit with the historical, removed <see cref="JointP2P"/></summary>
        Character = 0x00002000,
        /// <summary>Historically marked a line point-to-point joint connection (the feature was
        /// removed early in Second Life's history); the viewer now uses this bit for whether the
        /// object is volume-detect (phantom, but still raises collision events) — see
        /// <see cref="VolumeDetect"/></summary>
        JointLP2P = 0x00004000,
        /// <summary>Whether this object is volume-detect: phantom (no physical collisions) but
        /// still raises collision-start/end events (the viewer's FLAGS_VOLUME_DETECT); shares its
        /// bit with the historical, removed <see cref="JointLP2P"/></summary>
        VolumeDetect = 0x00004000,
        /// <summary>Deprecated; the feature this historically named (a jointed wheel) was removed
        /// early in Second Life's history. The viewer now uses this bit for whether the object is
        /// included in search — see <see cref="IncludeInSearch"/></summary>
        JointWheel = 0x00008000,
        /// <summary>Whether this object is included in search results (the viewer's
        /// FLAGS_INCLUDE_IN_SEARCH); shares its bit with the historical, removed
        /// <see cref="JointWheel"/></summary>
        IncludeInSearch = 0x00008000,
        /// <summary>Whether anyone can drop inventory items onto this object</summary>
        AllowInventoryDrop = 0x00010000,
        /// <summary>Whether this object can be transferred to a new owner</summary>
        ObjectTransfer = 0x00020000,
        /// <summary>Whether this object is owned by a group</summary>
        ObjectGroupOwned = 0x00040000,
        /// <summary>Deprecated</summary>
        ObjectYouOfficer = 0x00080000,
        /// <summary>Whether the camera is decoupled from the avatar while interacting with this
        /// object</summary>
        CameraDecoupled = 0x00100000,
        /// <summary>Whether this object is the source of the agent's current animation</summary>
        AnimSource = 0x00200000,
        /// <summary>Whether this object is the source of the agent's current camera view</summary>
        CameraSource = 0x00400000,
        /// <summary>Whether this object casts shadows (this bit is no longer used by the viewer)</summary>
        CastShadows = 0x00800000,
        /// <summary>Server flag, will not be sent to clients. Specifies that
        /// the object is destroyed when it touches a simulator edge</summary>
        DieAtEdge = 0x01000000,
        /// <summary>Server flag, will not be sent to clients. Specifies that
        /// the object will be returned to the owner's inventory when it
        /// touches a simulator edge</summary>
        ReturnAtEdge = 0x02000000,
        /// <summary>Server flag, will not be sent to clients.</summary>
        Sandbox = 0x04000000,
        /// <summary>Server flag, will not be sent to client. Specifies that
        /// the object is hovering/flying</summary>
        Flying = 0x08000000,
        /// <summary>Whether the object's owner can modify it</summary>
        ObjectOwnerModify = 0x10000000,
        /// <summary>Whether this object is temporary and will be deleted shortly after being rezzed</summary>
        TemporaryOnRez = 0x20000000,
        /// <summary>Whether this object is temporary (this bit is no longer used by the viewer;
        /// see <see cref="TemporaryOnRez"/>)</summary>
        Temporary = 0x40000000,
        /// <summary>Whether this object's data is zlib-compressed (this bit is no longer used by
        /// the viewer)</summary>
        ZlibCompressed = 0x80000000
    }

    /// <summary>
    /// Sound flags for sounds attached to primitives
    /// </summary>
    [Flags]
    public enum SoundFlags : byte
    {
        /// <summary>No sound flags set</summary>
        None = 0,
        /// <summary>Loop the sound</summary>
        Loop = 0x01,
        /// <summary>This object is the sync master for synced sounds</summary>
        SyncMaster = 0x02,
        /// <summary>This object is a sync slave, synced to the sync master's sound</summary>
        SyncSlave = 0x04,
        /// <summary>A sync-slave sound is waiting for its sync master to start</summary>
        SyncPending = 0x08,
        /// <summary>Queue this sound rather than interrupting the one currently playing</summary>
        Queue = 0x10,
        /// <summary>Stop the currently playing sound</summary>
        Stop = 0x20
    }

    public enum ProfileCurve : byte
    {
        Circle = 0x00,
        Square = 0x01,
        IsoTriangle = 0x02,
        EqualTriangle = 0x03,
        RightTriangle = 0x04,
        HalfCircle = 0x05
    }

    public enum HoleType : byte
    {
        Same = 0x00,
        Circle = 0x10,
        Square = 0x20,
        Triangle = 0x30
    }

    public enum PathCurve : byte
    {
        Line = 0x10,
        Circle = 0x20,
        Circle2 = 0x30,
        Test = 0x40,
        Flexible = 0x80
    }

    /// <summary>
    /// Material type for a primitive
    /// </summary>
    public enum Material : byte
    {
        /// <summary>Stone material</summary>
        Stone = 0,
        /// <summary>Metal material</summary>
        Metal,
        /// <summary>Glass material</summary>
        Glass,
        /// <summary>Wood material</summary>
        Wood,
        /// <summary>Flesh material</summary>
        Flesh,
        /// <summary>Plastic material</summary>
        Plastic,
        /// <summary>Rubber material</summary>
        Rubber,
        /// <summary>Light material</summary>
        Light
    }

    /// <summary>
    /// Used in a helper function to roughly determine prim shape
    /// </summary>
    public enum PrimType
    {
        Unknown,
        Box,
        Cylinder,
        Prism,
        Sphere,
        Torus,
        Tube,
        Ring,
        Sculpt,
        Mesh
    }

    /// <summary>
    /// Extra parameters for primitives, these flags are for features that have
    /// been added after the original ObjectFlags that has all eight bits 
    /// reserved already
    /// </summary>
    [Flags]
    public enum ExtraParamType : ushort
    {
        /// <summary>Whether this object has flexible parameters</summary>
        Flexible = 0x10,
        /// <summary>Whether this object has light parameters</summary>
        Light = 0x20,
        /// <summary>Whether this object is a sculpted prim</summary>
        Sculpt = 0x30,
        /// <summary>Whether this object is a light image map</summary>
        LightImage = 0x40,
        /// <summary>Whether this object is a mesh</summary>
        Mesh = 0x60,
        /// <summary>Extended Mesh</summary>
        ExtendedMesh = 0x70,
        /// <summary>Render material</summary>
        RenderMaterial = 0x80,
        /// <summary>Reflection probe</summary>
        ReflectionProbe = 0x90,
    }

    /// <summary>
    /// 
    /// </summary>
    public enum JointType : byte
    {
        /// <summary>Not a valid joint type</summary>
        Invalid = 0,
        /// <summary>A hinge joint</summary>
        Hinge = 1,
        /// <summary>A point-to-point joint</summary>
        Point = 2,
        // <summary></summary>
        //[Obsolete]
        //LPoint = 3,
        //[Obsolete]
        //Wheel = 4
    }

    /// <summary>
    /// 
    /// </summary>
    public enum SculptType : byte
    {
        /// <summary>Not a sculpted prim</summary>
        None = 0,
        /// <summary>The sculpt map is wrapped as a sphere</summary>
        Sphere = 1,
        /// <summary>The sculpt map is wrapped as a torus</summary>
        Torus = 2,
        /// <summary>The sculpt map is wrapped as a plane</summary>
        Plane = 3,
        /// <summary>The sculpt map is wrapped as a cylinder</summary>
        Cylinder = 4,
        /// <summary>The prim is a mesh rather than a sculpt map</summary>
        Mesh = 5,
        /// <summary>Invert the sculpt map's normals</summary>
        Invert = 64,
        /// <summary>Mirror the sculpt map</summary>
        Mirror = 128
    }

    /// <summary>
    /// 
    /// </summary>
    public enum FaceType : ushort
    {
        /// <summary>The face capping the start of the path (for example, the bottom of a cylinder)</summary>
        PathBegin = 0x1 << 0,
        /// <summary>The face capping the end of the path (for example, the top of a cylinder)</summary>
        PathEnd = 0x1 << 1,
        /// <summary>The inner face revealed by a hollow cut</summary>
        InnerSide = 0x1 << 2,
        /// <summary>The face revealed at the start of a profile cut</summary>
        ProfileBegin = 0x1 << 3,
        /// <summary>The face revealed at the end of a profile cut</summary>
        ProfileEnd = 0x1 << 4,
        /// <summary>The first outer side face</summary>
        OuterSide0 = 0x1 << 5,
        /// <summary>The second outer side face</summary>
        OuterSide1 = 0x1 << 6,
        /// <summary>The third outer side face</summary>
        OuterSide2 = 0x1 << 7,
        /// <summary>The fourth outer side face</summary>
        OuterSide3 = 0x1 << 8
    }

    /// <summary>
    /// 
    /// </summary>
    public enum ObjectCategory
    {
        /// <summary>Not a valid category</summary>
        Invalid = -1,
        /// <summary>No category</summary>
        None = 0,
        /// <summary>Objects owned by the parcel owner</summary>
        Owner,
        /// <summary>Objects owned by the parcel's group</summary>
        Group,
        /// <summary>Objects owned by residents other than the parcel owner or group</summary>
        Other,
        /// <summary>Objects currently selected</summary>
        Selected,
        /// <summary>Temporary objects</summary>
        Temporary
    }

    /// <summary>
    /// Attachment points for objects on avatar bodies
    /// </summary>
    /// <remarks>
    /// Both InventoryObject and InventoryAttachment types can be attached
    ///</remarks>
    public enum AttachmentPoint : byte
    {
        /// <summary>Right hand if object was not previously attached</summary>
        [EnumInfo(Text = "Default")]
        Default = 0,
        /// <summary>Chest</summary>
        [EnumInfo(Text = "Chest")]
        Chest = 1,
        /// <summary>Skull</summary>
        [EnumInfo(Text = "Head")]
        Skull,
        /// <summary>Left shoulder</summary>
        [EnumInfo(Text = "Left Shoulder")]
        LeftShoulder,
        /// <summary>Right shoulder</summary>
        [EnumInfo(Text = "Right Shoulder")]
        RightShoulder,
        /// <summary>Left hand</summary>
        [EnumInfo(Text = "Left Hand")]
        LeftHand,
        /// <summary>Right hand</summary>
        [EnumInfo(Text = "Right Hand")]
        RightHand,
        /// <summary>Left foot</summary>
        [EnumInfo(Text = "Left Foot")]
        LeftFoot,
        /// <summary>Right foot</summary>
        [EnumInfo(Text = "Right Foot")]
        RightFoot,
        /// <summary>Spine</summary>
        [EnumInfo(Text = "Back")]
        Spine,
        /// <summary>Pelvis</summary>
        [EnumInfo(Text = "Pelvis")]
        Pelvis,
        /// <summary>Mouth</summary>
        [EnumInfo(Text = "Mouth")]
        Mouth,
        /// <summary>Chin</summary>
        [EnumInfo(Text = "Chin")]
        Chin,
        /// <summary>Left ear</summary>
        [EnumInfo(Text = "Left Ear")]
        LeftEar,
        /// <summary>Right ear</summary>
        [EnumInfo(Text = "Right Ear")]
        RightEar,
        /// <summary>Left eyeball</summary>
        [EnumInfo(Text = "Left Eye")]
        LeftEyeball,
        /// <summary>Right eyeball</summary>
        [EnumInfo(Text = "Right Eye")]
        RightEyeball,
        /// <summary>Nose</summary>
        [EnumInfo(Text = "Nose")]
        Nose,
        /// <summary>Right upper arm</summary>
        [EnumInfo(Text = "Right Upper Arm")]
        RightUpperArm,
        /// <summary>Right forearm</summary>
        [EnumInfo(Text = "Right Lower Arm")]
        RightForearm,
        /// <summary>Left upper arm</summary>
        [EnumInfo(Text = "Left Upper Arm")]
        LeftUpperArm,
        /// <summary>Left forearm</summary>
        [EnumInfo(Text = "Left Lower Arm")]
        LeftForearm,
        /// <summary>Right hip</summary>
        [EnumInfo(Text = "Right Hip")]
        RightHip,
        /// <summary>Right upper leg</summary>
        [EnumInfo(Text = "Right Upper Leg")]
        RightUpperLeg,
        /// <summary>Right lower leg</summary>
        [EnumInfo(Text = "Right Lower Leg")]
        RightLowerLeg,
        /// <summary>Left hip</summary>
        [EnumInfo(Text = "Left Hip")]
        LeftHip,
        /// <summary>Left upper leg</summary>
        [EnumInfo(Text = "Left Upper Leg")]
        LeftUpperLeg,
        /// <summary>Left lower leg</summary>
        [EnumInfo(Text = "Left Lower Leg")]
        LeftLowerLeg,
        /// <summary>Stomach</summary>
        [EnumInfo(Text = "Belly")]
        Stomach,
        /// <summary>Left pectoral</summary>
        [EnumInfo(Text = "Left Pec")]
        LeftPec,
        /// <summary>Right pectoral</summary>
        [EnumInfo(Text = "Right Pec")]
        RightPec,
        /// <summary>HUD Center position 2</summary>
        [EnumInfo(Text = "HUD Center 2")]
        HUDCenter2,
        /// <summary>HUD Top-right</summary>
        [EnumInfo(Text = "HUD Top Right")]
        HUDTopRight,
        /// <summary>HUD Top</summary>
        [EnumInfo(Text = "HUD Top Center")]
        HUDTop,
        /// <summary>HUD Top-left</summary>
        [EnumInfo(Text = "HUD Top Left")]
        HUDTopLeft,
        /// <summary>HUD Center</summary>
        [EnumInfo(Text = "HUD Center 1")]
        HUDCenter,
        /// <summary>HUD Bottom-left</summary>
        [EnumInfo(Text = "HUD Bottom Left")]
        HUDBottomLeft,
        /// <summary>HUD Bottom</summary>
        [EnumInfo(Text = "HUD Bottom")]
        HUDBottom,
        /// <summary>HUD Bottom-right</summary>
        [EnumInfo(Text = "HUD Bottom Right")]
        HUDBottomRight,
        /// <summary>Neck</summary>
        [EnumInfo(Text = "Neck")]
        Neck,
        /// <summary>Avatar Center</summary>
        [EnumInfo(Text = "Avatar Center")]
        Root,
        /// <summary>Left Ring Finger</summary>
        [EnumInfo(Text = "Left Ring Finger")]
        LeftHandRing,
        /// <summary>Right Ring Finger</summary>
        [EnumInfo(Text = "Right Ring Finger")]
        RightHandRing,
        /// <summary>Tail Base</summary>
        [EnumInfo(Text = "Tail Base")]
        TailBase,
        /// <summary>Tail Tip</summary>
        [EnumInfo(Text = "Tail Tip")]
        TailTip,
        /// <summary>Left Wing</summary>
        [EnumInfo(Text = "Left Wing")]
        LeftWing,
        /// <summary>Right Wing</summary>
        [EnumInfo(Text = "Right Wing")]
        RightWing,
        /// <summary>Jaw</summary>
        [EnumInfo(Text = "Jaw")]
        Jaw,
        /// <summary>Alt Left Ear</summary>
        [EnumInfo(Text = "Alt Left Ear")]
        AltLeftEar,
        /// <summary>Alt Right Ear</summary>
        [EnumInfo(Text = "Alt Right Ear")]
        AltRightEar,
        /// <summary>Alt Left Eye</summary>
        [EnumInfo(Text = "Alt Left Eye")]
        AltLeftEye,
        /// <summary>Alt Right Eye</summary>
        [EnumInfo(Text = "Alt Right Eye")]
        AltRightEye,
        /// <summary>Tongue</summary>
        [EnumInfo(Text = "Tongue")]
        Tongue,
        /// <summary>Groin</summary>
        [EnumInfo(Text = "Groin")]
        Groin,
        /// <summary>Left Hind Foot</summary>
        [EnumInfo(Text = "Left Hind Foot")]
        LeftHindFoot,
        /// <summary>Right Hind Foot</summary>
        [EnumInfo(Text = "Right Hind Foot")]
        RightHindFoot,
    }

    /// <summary>
    /// Action associated with clicking on an object
    /// </summary>
    public enum ClickAction : byte
    {
        /// <summary>Touch object</summary>
        Touch = 0,
        /// <summary>Sit on object</summary>
        Sit = 1,
        /// <summary>Purchase object or contents</summary>
        Buy = 2,
        /// <summary>Pay the object</summary>
        Pay = 3,
        /// <summary>Open task inventory</summary>
        OpenTask = 4,
        /// <summary>Play parcel media</summary>
        PlayMedia = 5,
        /// <summary>Open parcel media</summary>
        OpenMedia = 6
    }

    /// <summary>
    /// Type of physics representation used for this prim in the simulator
    /// </summary>
    public enum PhysicsShapeType : byte
    {
        /// <summary>Use prim physics form this object</summary>
        Prim = 0,
        /// <summary>No physics, prim doesn't collide</summary>
        None,
        /// <summary>Use convex hull represantion of this prim</summary>
        ConvexHull
    }
}