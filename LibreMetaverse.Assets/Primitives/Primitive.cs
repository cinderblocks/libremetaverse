/*
 * Copyright (c) 2026, Sjofn LLC.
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
using System.Collections.Generic;
using System.Linq;
using LibreMetaverse.StructuredData;

namespace LibreMetaverse
{
    public partial class Primitive : IEquatable<Primitive>
    {
        // Used for packing and unpacking parameters
        protected const float CUT_QUANTA = 0.00002f;
        protected const float SCALE_QUANTA = 0.01f;
        protected const float SHEAR_QUANTA = 0.01f;
        protected const float TAPER_QUANTA = 0.01f;
        protected const float REV_QUANTA = 0.015f;
        protected const float HOLLOW_QUANTA = 0.00002f;

        #region Subclasses

        /// <summary>
        /// Parameters used to construct a visual representation of a primitive
        /// </summary>
        public class ConstructionData
        {
            private const byte PROFILE_MASK = 0x0F;
            private const byte HOLE_MASK = 0xF0;

            /// <summary>The packed byte holding the profile curve and hollow (hole) type</summary>
            public byte profileCurve;
            /// <summary>The type of curve the path follows (straight line, circle, etc.)</summary>
            public PathCurve PathCurve;
            /// <summary>Where along the path the extrusion ends (the "path cut" end)</summary>
            public float PathEnd;
            /// <summary>Offsets the path's radius from the shape's center, used for ring, tube and
            /// torus shapes</summary>
            public float PathRadiusOffset;
            /// <summary>Skews the path to one side, used for ring, tube and torus shapes</summary>
            public float PathSkew;
            /// <summary>The path's scale (hole size) along X at the shape's ends</summary>
            public float PathScaleX;
            /// <summary>The path's scale (hole size) along Y at the shape's ends</summary>
            public float PathScaleY;
            /// <summary>Shears (skews) the top of the path along X</summary>
            public float PathShearX;
            /// <summary>Shears (skews) the top of the path along Y</summary>
            public float PathShearY;
            /// <summary>Tapers the path along X, narrowing one end relative to the other</summary>
            public float PathTaperX;
            /// <summary>Tapers the path along Y, narrowing one end relative to the other</summary>
            public float PathTaperY;
            /// <summary>Where along the path the extrusion begins (the "path cut" start)</summary>
            public float PathBegin;
            /// <summary>The total twist applied along the path</summary>
            public float PathTwist;
            /// <summary>The twist at the start of the path</summary>
            public float PathTwistBegin;
            /// <summary>The number of revolutions the path makes, used for ring, tube and torus
            /// shapes</summary>
            public float PathRevolutions;
            /// <summary>Where around the profile the cross-section begins (the "profile cut" start)</summary>
            public float ProfileBegin;
            /// <summary>Where around the profile the cross-section ends (the "profile cut" end)</summary>
            public float ProfileEnd;
            /// <summary>How hollow the cross-section is, from 0.0 (solid) up toward 1.0 (maximally
            /// hollow)</summary>
            public float ProfileHollow;

            /// <summary>The prim's material type, affecting its physics and collision sound</summary>
            public Material Material;
            /// <summary>A packed byte whose meaning depends on <see cref="PCode"/>; for a Prim,
            /// encodes the avatar attachment point</summary>
            public byte State;
            /// <summary>The primitive type code (prim, avatar, grass, tree, particle system)</summary>
            public PCode PCode;

            #region Properties

            /// <summary>Attachment point to an avatar</summary>
            public AttachmentPoint AttachmentPoint
            {
                get { return (AttachmentPoint)Utils.SwapWords(State); }
                set { State = (byte)Utils.SwapWords((byte)value); }
            }

            /// <summary>The shape of the profile's cross-section (circle, square, triangle, etc.)</summary>
            public ProfileCurve ProfileCurve
            {
                get { return (ProfileCurve)(profileCurve & PROFILE_MASK); }
                set
                {
                    profileCurve &= HOLE_MASK;
                    profileCurve |= (byte)value;
                }
            }

            /// <summary>The shape of the hollow cut-out in the profile</summary>
            public HoleType ProfileHole
            {
                get { return (HoleType)(profileCurve & HOLE_MASK); }
                set
                {
                    profileCurve &= PROFILE_MASK;
                    profileCurve |= (byte)value;
                }
            }

            /// <summary>The path's scale at its beginning, derived from <see cref="PathScaleX"/>
            /// and <see cref="PathScaleY"/></summary>
            public Vector2 PathBeginScale
            {
                get
                {
                    Vector2 begin = new Vector2(1f, 1f);
                    if (PathScaleX > 1f)
                        begin.X = 2f - PathScaleX;
                    if (PathScaleY > 1f)
                        begin.Y = 2f - PathScaleY;
                    return begin;
                }
            }

            /// <summary>The path's scale at its end, derived from <see cref="PathScaleX"/> and
            /// <see cref="PathScaleY"/></summary>
            public Vector2 PathEndScale
            {
                get
                {
                    Vector2 end = new Vector2(1f, 1f);
                    if (PathScaleX < 1f)
                        end.X = PathScaleX;
                    if (PathScaleY < 1f)
                        end.Y = PathScaleY;
                    return end;
                }
            }

            #endregion Properties

            /// <summary>
            /// Calculdates hash code for prim construction data
            /// </summary>
            /// <returns>The has</returns>
            public override int GetHashCode()
            {
                return profileCurve.GetHashCode()
                    ^ PathCurve.GetHashCode()
                    ^ PathEnd.GetHashCode()
                    ^ PathRadiusOffset.GetHashCode()
                    ^ PathSkew.GetHashCode()
                    ^ PathScaleX.GetHashCode()
                    ^ PathScaleY.GetHashCode()
                    ^ PathShearX.GetHashCode()
                    ^ PathShearY.GetHashCode()
                    ^ PathTaperX.GetHashCode()
                    ^ PathTaperY.GetHashCode()
                    ^ PathBegin.GetHashCode()
                    ^ PathTwist.GetHashCode()
                    ^ PathTwistBegin.GetHashCode()
                    ^ PathRevolutions.GetHashCode()
                    ^ ProfileBegin.GetHashCode()
                    ^ ProfileEnd.GetHashCode()
                    ^ ProfileHollow.GetHashCode()
                    ^ Material.GetHashCode()
                    ^ State.GetHashCode()
                    ^ PCode.GetHashCode();
            }

            /// <summary>
            /// Default constructor
            /// </summary>
            public ConstructionData()
            {
            }

            /// <summary>
            /// Copy constructor
            /// </summary>
            public ConstructionData(ConstructionData other)
            {
                if (other == null) return;
                profileCurve = other.profileCurve;
                PathCurve = other.PathCurve;
                PathEnd = other.PathEnd;
                PathRadiusOffset = other.PathRadiusOffset;
                PathSkew = other.PathSkew;
                PathScaleX = other.PathScaleX;
                PathScaleY = other.PathScaleY;
                PathShearX = other.PathShearX;
                PathShearY = other.PathShearY;
                PathTaperX = other.PathTaperX;
                PathTaperY = other.PathTaperY;
                PathBegin = other.PathBegin;
                PathTwist = other.PathTwist;
                PathTwistBegin = other.PathTwistBegin;
                PathRevolutions = other.PathRevolutions;
                ProfileBegin = other.ProfileBegin;
                ProfileEnd = other.ProfileEnd;
                ProfileHollow = other.ProfileHollow;
                Material = other.Material;
                State = other.State;
                PCode = other.PCode;
            }
        }

        /// <summary>
        /// Information on the flexible properties of a primitive
        /// </summary>
        public class FlexibleData
        {
            /// <summary>The flexible object's softness, controlling how many segments it bends in</summary>
            public int Softness;
            /// <summary>How strongly gravity pulls on the flexible object</summary>
            public float Gravity;
            /// <summary>How strongly air resistance dampens the flexible object's motion</summary>
            public float Drag;
            /// <summary>How strongly wind affects the flexible object</summary>
            public float Wind;
            /// <summary>How strongly the flexible object springs back toward its rest shape</summary>
            public float Tension;
            /// <summary>A constant force applied to the flexible object's tip</summary>
            public Vector3 Force;

            /// <summary>
            /// Default constructor
            /// </summary>
            public FlexibleData()
            {
            }

            /// <summary>
            /// 
            /// </summary>
            /// <param name="data"></param>
            /// <param name="pos"></param>
            public FlexibleData(byte[] data, int pos)
            {
                if (data.Length >= 5)
                {
                    Softness = ((data[pos] & 0x80) >> 6) | ((data[pos + 1] & 0x80) >> 7);

                    Tension = (float)(data[pos++] & 0x7F) / 10.0f;
                    Drag = (float)(data[pos++] & 0x7F) / 10.0f;
                    Gravity = (float)(data[pos++] / 10.0f) - 10.0f;
                    Wind = (float)data[pos++] / 10.0f;
                    Force = new Vector3(data, pos);
                }
                else
                {
                    Softness = 0;

                    Tension = 0.0f;
                    Drag = 0.0f;
                    Gravity = 0.0f;
                    Wind = 0.0f;
                    Force = Vector3.Zero;
                }
            }

            /// <summary>
            /// 
            /// </summary>
            /// <returns></returns>
            public byte[] GetBytes()
            {
                byte[] data = new byte[16];
                int i = 0;

                // Softness is packed in the upper bits of tension and drag
                data[i] = (byte)((Softness & 2) << 6);
                data[i + 1] = (byte)((Softness & 1) << 7);

                data[i++] |= (byte)((byte)(Tension * 10.01f) & 0x7F);
                data[i++] |= (byte)((byte)(Drag * 10.01f) & 0x7F);
                data[i++] = (byte)((Gravity + 10.0f) * 10.01f);
                data[i++] = (byte)(Wind * 10.01f);

                Force.GetBytes().CopyTo(data, i);

                return data;
            }

            /// <summary>
            /// 
            /// </summary>
            /// <returns></returns>
            public OSD GetOSD()
            {
                OSDMap map = new OSDMap();

                map["simulate_lod"] = OSD.FromInteger(Softness);
                map["gravity"] = OSD.FromReal(Gravity);
                map["air_friction"] = OSD.FromReal(Drag);
                map["wind_sensitivity"] = OSD.FromReal(Wind);
                map["tension"] = OSD.FromReal(Tension);
                map["user_force"] = OSD.FromVector3(Force);

                return map;
            }

            public static FlexibleData FromOSD(OSD osd)
            {
                FlexibleData flex = new FlexibleData();

                if (osd.Type == OSDType.Map)
                {
                    OSDMap map = (OSDMap)osd;

                    flex.Softness = map["simulate_lod"].AsInteger();
                    flex.Gravity = (float)map["gravity"].AsReal();
                    flex.Drag = (float)map["air_friction"].AsReal();
                    flex.Wind = (float)map["wind_sensitivity"].AsReal();
                    flex.Tension = (float)map["tension"].AsReal();
                    flex.Force = ((OSDArray)map["user_force"]).AsVector3();
                }

                return flex;
            }

            public override int GetHashCode()
            {
                return
                    Softness.GetHashCode() ^
                    Gravity.GetHashCode() ^
                    Drag.GetHashCode() ^
                    Wind.GetHashCode() ^
                    Tension.GetHashCode() ^
                    Force.GetHashCode();
            }
        }

        /// <summary>
        /// Information on the light properties of a primitive
        /// </summary>
        public class LightData
        {
            /// <summary>The light's color</summary>
            public Color4 Color;
            /// <summary>The light's intensity, from 0.0 to 1.0</summary>
            public float Intensity;
            /// <summary>The light's radius</summary>
            public float Radius;
            /// <summary>The projector light's field-of-view cutoff angle, in radians</summary>
            public float Cutoff;
            /// <summary>How quickly the light's intensity falls off with distance</summary>
            public float Falloff;

            /// <summary>
            /// Default constructor
            /// </summary>
            public LightData()
            {
            }

            /// <summary>
            /// 
            /// </summary>
            /// <param name="data"></param>
            /// <param name="pos"></param>
            public LightData(byte[] data, int pos)
            {
                if (data.Length - pos >= 16)
                {
                    Color = new Color4(data, pos, false);
                    Radius = Utils.BytesToFloat(data, pos + 4);
                    Cutoff = Utils.BytesToFloat(data, pos + 8);
                    Falloff = Utils.BytesToFloat(data, pos + 12);

                    // Alpha in color is actually intensity
                    Intensity = Color.A;
                    Color = new Color4(Color.R, Color.G, Color.B, 1f);
                }
                else
                {
                    Color = Color4.Black;
                    Radius = 0f;
                    Cutoff = 0f;
                    Falloff = 0f;
                    Intensity = 0f;
                }
            }

            /// <summary>
            /// 
            /// </summary>
            /// <returns></returns>
            public byte[] GetBytes()
            {
                byte[] data = new byte[16];

                // Alpha channel in color is intensity
                Color4 tmpColor = new Color4(Color.R, Color.G, Color.B, Utils.Clamp(Intensity, 0f, 1f));
                tmpColor.GetBytes().CopyTo(data, 0);
                Utils.FloatToBytes(Radius, data, 4);
                Utils.FloatToBytes(Cutoff, data, 8);
                Utils.FloatToBytes(Falloff, data, 12);

                return data;
            }

            public OSD GetOSD()
            {
                OSDMap map = new OSDMap();

                map["color"] = OSD.FromColor4(Color);
                map["intensity"] = OSD.FromReal(Intensity);
                map["radius"] = OSD.FromReal(Radius);
                map["cutoff"] = OSD.FromReal(Cutoff);
                map["falloff"] = OSD.FromReal(Falloff);

                return map;
            }

            public static LightData FromOSD(OSD osd)
            {
                LightData light = new LightData();

                if (osd.Type == OSDType.Map)
                {
                    OSDMap map = (OSDMap)osd;

                    light.Color = ((OSDArray)map["color"]).AsColor4();
                    light.Intensity = (float)map["intensity"].AsReal();
                    light.Radius = (float)map["radius"].AsReal();
                    light.Cutoff = (float)map["cutoff"].AsReal();
                    light.Falloff = (float)map["falloff"].AsReal();
                }

                return light;
            }

            public override int GetHashCode()
            {
                return
                    Color.GetHashCode() ^
                    Intensity.GetHashCode() ^
                    Radius.GetHashCode() ^
                    Cutoff.GetHashCode() ^
                    Falloff.GetHashCode();
            }

            /// <summary>
            /// 
            /// </summary>
            /// <returns></returns>
            public override string ToString()
            {
                return $"Color: {Color} Intensity: {Intensity} Radius: {Radius} Cutoff: {Cutoff} Falloff: {Falloff}";
            }
        }

        /// <summary>
        /// Reflection probe parameters (PARAMS_REFLECTION_PROBE = 0x90). Marks an object as a
        /// Reflection Probe -- an invisible-by-default volume whose captured surroundings light
        /// nearby PBR materials' indirect specular/diffuse term -- and, when <see cref="IsMirror"/>
        /// is set, as a "hero probe": a dedicated real-time planar mirror rendered onto the
        /// object's own faces. Corresponds to LLReflectionProbeParams in the SL C++ viewer.
        /// </summary>
        public class ReflectionProbeData
        {
            /// <summary>How strongly this probe's capture lights surrounding PBR surfaces
            /// (LLReflectionProbeParams::mAmbiance, range [0, 100]).</summary>
            public float Ambiance;
            /// <summary>Far clip distance used when rendering this probe's capture, in metres
            /// (LLReflectionProbeParams::mClipDistance, range [0, 1024]; 0 means "use the probe's
            /// own influence-volume radius").</summary>
            public float ClipDistance;
            /// <summary>True for a box-shaped influence volume; false for a sphere (the object's
            /// own scale/shape otherwise provides the volume's extent either way).</summary>
            public bool IsBox;
            /// <summary>True if avatars and other dynamic (non-static) objects should be
            /// rendered into this probe's capture, not just static scene geometry.</summary>
            public bool IsDynamic;
            /// <summary>True if this probe is a "hero probe": in addition to lighting nearby PBR
            /// materials, it renders a real-time mirror reflection directly onto the object's own
            /// faces. Gated server-side on the region advertising the <c>MirrorsEnabled</c>
            /// simulator feature (see <see cref="SimulatorFeatures.MirrorsEnabled"/>).</summary>
            public bool IsMirror;

            private const byte FlagBoxVolume = 0x01;
            private const byte FlagDynamic = 0x02;
            private const byte FlagMirror = 0x04;

            /// <summary>
            /// Default constructor
            /// </summary>
            public ReflectionProbeData()
            {
            }

            /// <summary>
            /// Decodes a reflection probe parameter: F32 ambiance, F32 clip distance, U8 flags
            /// (LLReflectionProbeParams::unpack) -- 9 bytes, no padding.
            /// </summary>
            /// <param name="data"></param>
            /// <param name="pos"></param>
            public ReflectionProbeData(byte[] data, int pos)
            {
                if (data.Length - pos >= 9)
                {
                    Ambiance = Utils.BytesToFloat(data, pos);
                    ClipDistance = Utils.BytesToFloat(data, pos + 4);
                    byte flags = data[pos + 8];
                    IsBox = (flags & FlagBoxVolume) != 0;
                    IsDynamic = (flags & FlagDynamic) != 0;
                    IsMirror = (flags & FlagMirror) != 0;
                }
                else
                {
                    Ambiance = 0f;
                    ClipDistance = 0f;
                    IsBox = false;
                    IsDynamic = false;
                    IsMirror = false;
                }
            }

            /// <summary>
            /// Encodes this parameter in the layout the constructor above reads
            /// (LLReflectionProbeParams::pack).
            /// </summary>
            /// <returns></returns>
            public byte[] GetBytes()
            {
                byte[] data = new byte[9];

                Utils.FloatToBytes(Ambiance, data, 0);
                Utils.FloatToBytes(ClipDistance, data, 4);

                byte flags = 0;
                if (IsBox) flags |= FlagBoxVolume;
                if (IsDynamic) flags |= FlagDynamic;
                if (IsMirror) flags |= FlagMirror;
                data[8] = flags;

                return data;
            }

            public OSD GetOSD()
            {
                OSDMap map = new OSDMap();

                map["ambiance"] = OSD.FromReal(Ambiance);
                map["clip_distance"] = OSD.FromReal(ClipDistance);
                map["is_box"] = OSD.FromBoolean(IsBox);
                map["is_dynamic"] = OSD.FromBoolean(IsDynamic);
                map["is_mirror"] = OSD.FromBoolean(IsMirror);

                return map;
            }

            public static ReflectionProbeData FromOSD(OSD osd)
            {
                ReflectionProbeData probe = new ReflectionProbeData();

                if (osd.Type == OSDType.Map)
                {
                    OSDMap map = (OSDMap)osd;

                    probe.Ambiance = (float)map["ambiance"].AsReal();
                    probe.ClipDistance = (float)map["clip_distance"].AsReal();
                    probe.IsBox = map["is_box"].AsBoolean();
                    probe.IsDynamic = map["is_dynamic"].AsBoolean();
                    probe.IsMirror = map["is_mirror"].AsBoolean();
                }

                return probe;
            }

            public override int GetHashCode()
            {
                return
                    Ambiance.GetHashCode() ^
                    ClipDistance.GetHashCode() ^
                    IsBox.GetHashCode() ^
                    IsDynamic.GetHashCode() ^
                    IsMirror.GetHashCode();
            }

            public override string ToString()
            {
                return $"Ambiance: {Ambiance} ClipDistance: {ClipDistance} IsBox: {IsBox} IsDynamic: {IsDynamic} IsMirror: {IsMirror}";
            }
        }

        /// <summary>
        /// Information on the light properties of a primitive as texture map
        /// </summary>
        public class LightImage
        {
            /// <summary>The UUID of the texture the projector light projects</summary>
            public UUID LightTexture;
            /// <summary>The projector's field-of-view, focus, and ambiance, packed as X/Y/Z</summary>
            public Vector3 Params;

            /// <summary>
            /// Default constructor
            /// </summary>
            public LightImage()
            {
            }

            /// <summary>
            /// 
            /// </summary>
            /// <param name="data"></param>
            /// <param name="pos"></param>
            public LightImage(byte[] data, int pos)
            {
                if (data.Length - pos >= 28)
                {
                    LightTexture = new UUID(data, pos);
                    Params = new Vector3(data, pos + 16);
                }
                else
                {
                    LightTexture = UUID.Zero;
                    Params = Vector3.Zero;
                }
            }

            /// <summary>
            /// 
            /// </summary>
            /// <returns></returns>
            public byte[] GetBytes()
            {
                byte[] data = new byte[28];

                // Alpha channel in color is intensity
                LightTexture.ToBytes(data, 0);
                Params.ToBytes(data, 16);

                return data;
            }

            public OSD GetOSD()
            {
                OSDMap map = new OSDMap();

                map["texture"] = OSD.FromUUID(LightTexture);
                map["params"] = OSD.FromVector3(Params);

                return map;
            }

            public static LightImage FromOSD(OSD osd)
            {
                LightImage light = new LightImage();

                if (osd.Type == OSDType.Map)
                {
                    OSDMap map = (OSDMap)osd;

                    light.LightTexture = map["texture"].AsUUID();
                    light.Params = map["params"].AsVector3();
                }

                return light;
            }

            public override int GetHashCode()
            {
                return LightTexture.GetHashCode() ^ Params.GetHashCode();
            }

            /// <summary>
            /// 
            /// </summary>
            /// <returns></returns>
            public override string ToString()
            {
                return $"LightTexture: {LightTexture} Params; {Params}";
            }
        }

        /// <summary>
        /// Information on the sculpt properties of a sculpted primitive
        /// </summary>
        public class SculptData
        {
            public UUID SculptTexture;
            private byte type;

            public SculptType Type
            {
                get { return (SculptType)(type & 7); }
                set { type = (byte)value; }
            }

            /// <summary>
            /// Render inside out (inverts the normals).
            /// </summary>
            public bool Invert
            {
                get { return ((type & (byte)SculptType.Invert) != 0); }
            }

            /// <summary>
            /// Render an X axis mirror of the sculpty.
            /// </summary>
            public bool Mirror
            {
                get { return ((type & (byte)SculptType.Mirror) != 0); }
            }            

            /// <summary>
            /// Default constructor
            /// </summary>
            public SculptData()
            {
            }

            /// <summary>
            /// 
            /// </summary>
            /// <param name="data"></param>
            /// <param name="pos"></param>
            public SculptData(byte[] data, int pos)
            {
                if (data.Length >= 17)
                {
                    SculptTexture = new UUID(data, pos);
                    type = data[pos + 16];
                }
                else
                {
                    SculptTexture = UUID.Zero;
                    type = (byte)SculptType.None;
                }
            }

            public byte[] GetBytes()
            {
                byte[] data = new byte[17];

                SculptTexture.GetBytes().CopyTo(data, 0);
                data[16] = type;

                return data;
            }

            public OSD GetOSD()
            {
                OSDMap map = new OSDMap();

                map["texture"] = OSD.FromUUID(SculptTexture);
                map["type"] = OSD.FromInteger(type);

                return map;
            }

            public static SculptData FromOSD(OSD osd)
            {
                SculptData sculpt = new SculptData();

                if (osd.Type == OSDType.Map)
                {
                    OSDMap map = (OSDMap)osd;

                    sculpt.SculptTexture = map["texture"].AsUUID();
                    sculpt.type = (byte)map["type"].AsInteger();
                }

                return sculpt;
            }

            public override int GetHashCode()
            {
                return SculptTexture.GetHashCode() ^ type.GetHashCode();
            }
        }

        /// <summary>
        /// Extended properties to describe an object
        /// </summary>
        public class ObjectProperties
        {
            /// <summary>The UUID of the object these properties describe</summary>
            public UUID ObjectID;
            /// <summary>The UUID of the object's original creator</summary>
            public UUID CreatorID;
            /// <summary>The UUID of the object's current owner</summary>
            public UUID OwnerID;
            /// <summary>The UUID of the group this object is set to, or deeded to</summary>
            public UUID GroupID;
            /// <summary>When the object was created</summary>
            public DateTime CreationDate;
            /// <summary>The object's permissions (base, owner, group, everyone, next-owner masks)</summary>
            public Permissions Permissions;
            /// <summary>The object's ownership cost; no longer meaningfully used</summary>
            public int OwnershipCost;
            /// <summary>What kind of sale this is: not for sale, original, copy, or contents</summary>
            public SaleType SaleType;
            /// <summary>The object's sale price, if for sale</summary>
            public int SalePrice;
            /// <summary>The combined permissions of every item in the object's inventory</summary>
            public byte AggregatePerms;
            /// <summary>The combined permissions of the textures used by the object's inventory
            /// items</summary>
            public byte AggregatePermTextures;
            /// <summary>The combined permissions of the textures used by the object's inventory
            /// items, as seen by the owner</summary>
            public byte AggregatePermTexturesOwner;
            /// <summary>The object's category (owner, group, other, selected, or temporary)</summary>
            public ObjectCategory Category;
            /// <summary>A serial number that increments whenever the object's inventory changes</summary>
            public short InventorySerial;
            /// <summary>The UUID of the inventory item this object was rezzed from</summary>
            public UUID ItemID;
            /// <summary>The UUID of the inventory folder this object's item belongs in</summary>
            public UUID FolderID;
            /// <summary>The UUID of the task (object) this item was copied or rezzed from</summary>
            public UUID FromTaskID;
            /// <summary>The UUID of the object's previous owner</summary>
            public UUID LastOwnerID;
            /// <summary>The object's name</summary>
            public string Name;
            /// <summary>The object's description</summary>
            public string Description;
            /// <summary>The text shown in the touch/grab tooltip, set with llSetTouchText</summary>
            public string TouchName;
            /// <summary>The text shown in the sit tooltip, set with llSetSitText</summary>
            public string SitName;
            /// <summary>The UUIDs of every distinct texture used by the object's faces</summary>
            public UUID[] TextureIDs;

            /// <summary>
            /// Default constructor
            /// </summary>
            public ObjectProperties()
            {
                Name = string.Empty;
                Description = string.Empty;
                TouchName = string.Empty;
                SitName = string.Empty;
                TextureIDs = Array.Empty<UUID>();
            }

            /// <summary>
            /// Set the properties that are set in an ObjectPropertiesFamily packet
            /// </summary>
            /// <param name="props"><see cref="ObjectProperties"/> that has
            /// been partially filled by an ObjectPropertiesFamily packet</param>
            public void SetFamilyProperties(ObjectProperties props)
            {
                ObjectID = props.ObjectID;
                OwnerID = props.OwnerID;
                GroupID = props.GroupID;
                Permissions = props.Permissions;
                OwnershipCost = props.OwnershipCost;
                SaleType = props.SaleType;
                SalePrice = props.SalePrice;
                Category = props.Category;
                LastOwnerID = props.LastOwnerID;
                Name = props.Name;
                Description = props.Description;
            }

            public byte[] GetTextureIDBytes()
            {
                if (TextureIDs == null || TextureIDs.Length == 0)
                    return Utils.EmptyBytes;

                byte[] bytes = new byte[16 * TextureIDs.Length];
                for (int i = 0; i < TextureIDs.Length; i++)
                    TextureIDs[i].ToBytes(bytes, 16 * i);

                return bytes;
            }
        }

        /// <summary>
        /// Describes physics attributes of the prim
        /// </summary>
        public class PhysicsProperties
        {
            /// <summary>Primitive's local ID</summary>
            public uint LocalID;
            /// <summary>Density (1000 for normal density)</summary>
            public float Density;
            /// <summary>Friction</summary>
            public float Friction;
            /// <summary>Gravity multiplier (1 for normal gravity) </summary>
            public float GravityMultiplier;
            /// <summary>Type of physics representation of this primitive in the simulator</summary>
            public PhysicsShapeType PhysicsShapeType;
            /// <summary>Restitution</summary>
            public float Restitution;

            /// <summary>
            /// Creates PhysicsProperties from OSD
            /// </summary>
            /// <param name="osd">OSDMap with incoming data</param>
            /// <returns>Deserialized PhysicsProperties object</returns>
            public static PhysicsProperties FromOSD(OSD osd)
            {
                PhysicsProperties ret = new PhysicsProperties();

                if (osd is OSDMap map)
                {
                    ret.LocalID = map["LocalID"];
                    ret.Density = map["Density"];
                    ret.Friction = map["Friction"];
                    ret.GravityMultiplier = map["GravityMultiplier"];
                    ret.Restitution = map["Restitution"];
                    ret.PhysicsShapeType = (PhysicsShapeType)map["PhysicsShapeType"].AsInteger();
                }

                return ret;
            }

            /// <summary>
            /// Serializes PhysicsProperties to OSD
            /// </summary>
            /// <returns>OSDMap with serialized PhysicsProperties data</returns>
            public OSD GetOSD()
            {
                OSDMap map = new OSDMap(6);
                map["LocalID"] = LocalID;
                map["Density"] = Density;
                map["Friction"] = Friction;
                map["GravityMultiplier"] = GravityMultiplier;
                map["Restitution"] = Restitution;
                map["PhysicsShapeType"] = (int)PhysicsShapeType;
                return map;
            }
        }

        #endregion Subclasses

        #region Public Members

        /// <summary>The UUID of this object</summary>
        public UUID ID;
        /// <summary>The UUID of the group this object is set to, or deeded to</summary>
        public UUID GroupID;
        /// <summary>This object's simulator-local ID</summary>
        public uint LocalID;
        /// <summary>The local ID of this object's parent, or 0 if it has none</summary>
        public uint ParentID;
        /// <summary>The handle of the region this object is in</summary>
        public ulong RegionHandle;
        /// <summary>The object's flags, for example Physics, Phantom, or Temporary</summary>
        public PrimFlags Flags;
        /// <summary>Foliage type for this primitive. Only applicable if this
        /// primitive is foliage</summary>
        public Tree TreeSpecies;
        /// <summary>Returns the procedural rendering parameters for this tree's species.
        /// Only meaningful when <see cref="ConstructionData.PCode"/> is
        /// <see cref="PCode.Tree"/> or <see cref="PCode.NewTree"/>.</summary>
        public ref readonly TreeDefinition GetTreeDefinition() => ref TreeDefinitions.Get(TreeSpecies);
        /// <summary>Grass species when <see cref="ConstructionData.PCode"/> is <see cref="PCode.Grass"/>.
        /// The SL viewer stores the grass species in the object State byte, not in the tree extra-data byte.</summary>
        public Grass GrassSpecies
        {
            get => (Grass)PrimData.State;
            set => PrimData.State = (byte)value;
        }
        /// <summary>Returns the rendering parameters for this grass prim's species.
        /// Only meaningful when <see cref="ConstructionData.PCode"/> is <see cref="PCode.Grass"/>.</summary>
        public ref readonly GrassDefinition GetGrassDefinition() => ref GrassDefinitions.Get(GrassSpecies);
        /// <summary>Unknown</summary>
        public byte[] ScratchPad;
        /// <summary>The object's position</summary>
        public Vector3 Position;
        /// <summary>The object's scale (size)</summary>
        public Vector3 Scale;
        /// <summary>The object's rotation</summary>
        public Quaternion Rotation = Quaternion.Identity;
        /// <summary>The object's velocity</summary>
        public Vector3 Velocity;
        /// <summary>The object's angular velocity</summary>
        public Vector3 AngularVelocity;
        /// <summary>The object's acceleration</summary>
        public Vector3 Acceleration;
        /// <summary>The collision plane, used by avatars to determine ground collision; unused
        /// for ordinary objects</summary>
        public Vector4 CollisionPlane;
        /// <summary>The object's flexible-path parameters, if it is flexible</summary>
        public FlexibleData Flexible;
        /// <summary>The object's point-light parameters, if it is a light</summary>
        public LightData Light;
        /// <summary>The object's projector light-image parameters, if it is a projector</summary>
        public LightImage LightMap;
        /// <summary>The object's sculpt-map parameters, if it is a sculpted prim</summary>
        public SculptData? Sculpt;
        /// <summary>Extended mesh parameter flags (PARAMS_EXTENDED_MESH = 0x70). <see cref="GetExtraParamsBytes"/>
        /// writes the parameter only when this is non-zero; zero and an absent parameter mean the same thing.</summary>
        public UInt32 ExtendedMeshFlags;
        /// <summary>
        /// GLTF (PBR) material asset applied to each face, keyed by face index, from the render material
        /// parameter (PARAMS_RENDER_MATERIAL = 0x80); null if the object has none. Corresponds to
        /// LLRenderMaterialParams in the SL C++ viewer.
        /// </summary>
        public Dictionary<int, UUID>? RenderMaterials;
        /// <summary>
        /// Reflection probe parameters (PARAMS_REFLECTION_PROBE = 0x90), or null if the object is
        /// not a Reflection Probe. Corresponds to LLReflectionProbeParams in the SL C++ viewer.
        /// </summary>
        public ReflectionProbeData? ReflectionProbe;
        /// <summary>
        /// Current signaled animations for this object, or null if no ObjectAnimation packet has been received.
        /// Fully replaced on each ObjectAnimation update (not a delta).
        /// Corresponds to signaled_animation_map_t in LLObjectSignaledAnimationMap in the SL C++ viewer.
        /// </summary>
        public List<Animation>? SignaledAnimations;
        /// <summary>What happens when this object is clicked (touch, sit, buy, pay, open, etc.)</summary>
        public ClickAction ClickAction;
        /// <summary>The UUID of the sound attached to this object</summary>
        public UUID Sound;
        /// <summary>Identifies the owner if audio or a particle system is
        /// active</summary>
        public UUID OwnerID;
        /// <summary>Flags controlling how the attached sound plays (loop, sync master/slave, etc.)</summary>
        public SoundFlags SoundFlags;
        /// <summary>The volume of the attached sound</summary>
        public float SoundGain;
        /// <summary>The radius within which the attached sound can be heard</summary>
        public float SoundRadius;
        /// <summary>The hovering text (llSetText) displayed above this object</summary>
        public string Text;
        /// <summary>The color of the hovering text</summary>
        public Color4 TextColor;
        /// <summary>The URL of the media (web page) attached to this object</summary>
        public string MediaURL;
        /// <summary>The type of physics joint this object historically used (the feature was
        /// removed early in Second Life's history)</summary>
        public JointType Joint;
        /// <summary>The pivot point of this object's (now-removed) physics joint</summary>
        public Vector3 JointPivot;
        /// <summary>The axis or anchor of this object's (now-removed) physics joint</summary>
        public Vector3 JointAxisOrAnchor;
        /// <summary>The object's name-value pairs, for example an avatar's FirstName and LastName</summary>
        public NameValue[] NameValues = Array.Empty<NameValue>();
        /// <summary>The object's shape parameters</summary>
        public ConstructionData PrimData;
        /// <summary>The object's extended properties (name, description, permissions, sale info),
        /// if requested</summary>
        public ObjectProperties? Properties;
        /// <summary>Objects physics engine properties</summary>
        public PhysicsProperties? PhysicsProps;
        /// <summary>Extra data about primitive</summary>
        public object? Tag;
        /// <summary>Indicates if prim is attached to an avatar</summary>
        public bool IsAttachment;
        /// <summary>Number of clients referencing this prim</summary>
        public int ActiveClients = 0;
        /// <summary>
        /// CRC32 of the primitive data structure, as delivered over the network.
        /// </summary>
        public uint CRC;
        /// <summary>
        /// Number of children, indicated via the network.
        /// </summary>
        public int ChildCount;

        #endregion Public Members

        #region Properties

        /// <summary>Uses basic heuristics to estimate the primitive shape</summary>
        public PrimType Type
        {
            get
            {
                if (Sculpt != null && Sculpt.Type != SculptType.None && Sculpt.SculptTexture != UUID.Zero)
                {
                    if (Sculpt.Type == SculptType.Mesh)
                        return PrimType.Mesh;
                    else
                        return PrimType.Sculpt;
                }

                bool linearPath = (PrimData.PathCurve == PathCurve.Line || PrimData.PathCurve == PathCurve.Flexible);
                float scaleY = PrimData.PathScaleY;

                if (linearPath)
                {
                    switch (PrimData.ProfileCurve)
                    {
                        case ProfileCurve.Circle:
                            return PrimType.Cylinder;
                        case ProfileCurve.Square:
                            return PrimType.Box;
                        case ProfileCurve.IsoTriangle:
                        case ProfileCurve.EqualTriangle:
                        case ProfileCurve.RightTriangle:
                            return PrimType.Prism;
                        case ProfileCurve.HalfCircle:
                        default:
                            return PrimType.Unknown;
                    }
                }
                else
                {
                    switch (PrimData.PathCurve)
                    {
                        case PathCurve.Flexible:
                            return PrimType.Unknown;
                        case PathCurve.Circle:
                            switch (PrimData.ProfileCurve)
                            {
                                case ProfileCurve.Circle:
                                    if (scaleY > 0.75f)
                                        return PrimType.Sphere;
                                    else
                                        return PrimType.Torus;
                                case ProfileCurve.HalfCircle:
                                    return PrimType.Sphere;
                                case ProfileCurve.EqualTriangle:
                                    return PrimType.Ring;
                                case ProfileCurve.Square:
                                    if (scaleY <= 0.75f)
                                        return PrimType.Tube;
                                    else
                                        return PrimType.Unknown;
                                default:
                                    return PrimType.Unknown;
                            }
                        case PathCurve.Circle2:
                            if (PrimData.ProfileCurve == ProfileCurve.Circle)
                                return PrimType.Sphere;
                            else
                                return PrimType.Unknown;
                        default:
                            return PrimType.Unknown;
                    }
                }
            }
        }

        /// <summary>
        /// True if this is an animated object (PARAMS_EXTENDED_MESH with ANIMATED_MESH_ENABLED_FLAG set).
        /// Corresponds to LLVOVolume::isAnimatedObject() in the SL C++ viewer.
        /// </summary>
        public bool IsAnimatedObject => (ExtendedMeshFlags & 0x1u) != 0;

        #endregion Properties

        #region Constructors

        /// <summary>
        /// Default constructor
        /// </summary>
        public Primitive()
        {
            // Default a few null property values to String.Empty
            Text = string.Empty;
            MediaURL = string.Empty;
            // Default scale to 1,1,1
            Scale = Vector3.One;
            PrimData = new ConstructionData();
            // Initialize optional fields to safe defaults
            ScratchPad = Utils.EmptyBytes;
            Flexible = new FlexibleData();
            Light = new LightData();
            LightMap = new LightImage();
            FaceMedia = Array.Empty<MediaEntry>();
        }

        public Primitive(Primitive prim)
        {
            ID = prim.ID;
            GroupID = prim.GroupID;
            LocalID = prim.LocalID;
            ParentID = prim.ParentID;
            RegionHandle = prim.RegionHandle;
            Flags = prim.Flags;
            TreeSpecies = prim.TreeSpecies;
            if (prim.ScratchPad != null)
            {
                ScratchPad = new byte[prim.ScratchPad.Length];
                Buffer.BlockCopy(prim.ScratchPad, 0, ScratchPad, 0, ScratchPad.Length);
            }
            else
                ScratchPad = Utils.EmptyBytes;
            Position = prim.Position;
            Scale = prim.Scale;
            Rotation = prim.Rotation;
            Velocity = prim.Velocity;
            AngularVelocity = prim.AngularVelocity;
            Acceleration = prim.Acceleration;
            CollisionPlane = prim.CollisionPlane;
            Flexible = prim.Flexible;
            Light = prim.Light;
            LightMap = prim.LightMap;
            Sculpt = prim.Sculpt;
            // Ensure FaceMedia is initialized
            if (prim.FaceMedia != null)
            {
                FaceMedia = new MediaEntry[prim.FaceMedia.Length];
                for (int i = 0; i < prim.FaceMedia.Length; i++) FaceMedia[i] = prim.FaceMedia[i];
            }
            else
            {
                FaceMedia = Array.Empty<MediaEntry>();
            }
            ClickAction = prim.ClickAction;
            Sound = prim.Sound;
            OwnerID = prim.OwnerID;
            SoundFlags = prim.SoundFlags;
            SoundGain = prim.SoundGain;
            SoundRadius = prim.SoundRadius;
            Text = prim.Text;
            TextColor = prim.TextColor;
            MediaURL = prim.MediaURL;
            Joint = prim.Joint;
            JointPivot = prim.JointPivot;            
            JointAxisOrAnchor = prim.JointAxisOrAnchor;
            if (prim.NameValues != null)
            {
                if (NameValues.Length != prim.NameValues.Length)
                    NameValues = new NameValue[prim.NameValues.Length];
                Array.Copy(prim.NameValues, NameValues, prim.NameValues.Length);
            }
            else
                NameValues = Array.Empty<NameValue>();
            PrimData = prim.PrimData != null ? new ConstructionData(prim.PrimData) : new ConstructionData();
            Properties = prim.Properties;
            Textures = prim.Textures != null ? new TextureEntry(prim.Textures) : null;
            TextureAnim = prim.TextureAnim;
            ParticleSys = prim.ParticleSys;
        }

        #endregion Constructors

        #region Public Methods

        public virtual OSD GetOSD()
        {
            if (PrimData == null) PrimData = new ConstructionData();
            OSDMap path = new OSDMap(14);
            path["begin"] = OSD.FromReal(PrimData.PathBegin);
            path["curve"] = OSD.FromInteger((int)PrimData.PathCurve);
            path["end"] = OSD.FromReal(PrimData.PathEnd);
            path["radius_offset"] = OSD.FromReal(PrimData.PathRadiusOffset);
            path["revolutions"] = OSD.FromReal(PrimData.PathRevolutions);
            path["scale_x"] = OSD.FromReal(PrimData.PathScaleX);
            path["scale_y"] = OSD.FromReal(PrimData.PathScaleY);
            path["shear_x"] = OSD.FromReal(PrimData.PathShearX);
            path["shear_y"] = OSD.FromReal(PrimData.PathShearY);
            path["skew"] = OSD.FromReal(PrimData.PathSkew);
            path["taper_x"] = OSD.FromReal(PrimData.PathTaperX);
            path["taper_y"] = OSD.FromReal(PrimData.PathTaperY);
            path["twist"] = OSD.FromReal(PrimData.PathTwist);
            path["twist_begin"] = OSD.FromReal(PrimData.PathTwistBegin);

            OSDMap profile = new OSDMap(4);
            profile["begin"] = OSD.FromReal(PrimData.ProfileBegin);
            profile["curve"] = OSD.FromInteger((int)PrimData.ProfileCurve);
            profile["hole"] = OSD.FromInteger((int)PrimData.ProfileHole);
            profile["end"] = OSD.FromReal(PrimData.ProfileEnd);
            profile["hollow"] = OSD.FromReal(PrimData.ProfileHollow);

            OSDMap volume = new OSDMap(2);
            volume["path"] = path;
            volume["profile"] = profile;

            OSDMap prim = new OSDMap(20);
            if (Properties != null)
            {
                prim["name"] = OSD.FromString(Properties.Name);
                prim["description"] = OSD.FromString(Properties.Description);
            }
            else
            {
                prim["name"] = OSD.FromString("Object");
                prim["description"] = OSD.FromString(string.Empty);
            }

            prim["phantom"] = OSD.FromBoolean(((Flags & PrimFlags.Phantom) != 0));
            prim["physical"] = OSD.FromBoolean(((Flags & PrimFlags.Physics) != 0));
            prim["position"] = OSD.FromVector3(Position);
            prim["rotation"] = OSD.FromQuaternion(Rotation);
            prim["scale"] = OSD.FromVector3(Scale);
            prim["pcode"] = OSD.FromInteger((int)PrimData.PCode);
            prim["material"] = OSD.FromInteger((int)PrimData.Material);
            prim["shadows"] = OSD.FromBoolean(((Flags & PrimFlags.CastShadows) != 0));
            prim["state"] = OSD.FromInteger(PrimData.State);

            prim["id"] = OSD.FromUUID(ID);
            prim["localid"] = OSD.FromUInteger(LocalID);
            prim["parentid"] = OSD.FromUInteger(ParentID);

            prim["volume"] = volume;

            if (Textures != null)
                prim["textures"] = Textures.GetOSD();

            if ((TextureAnim.Flags & TextureAnimMode.ANIM_ON) != 0)
                prim["texture_anim"] = TextureAnim.GetOSD();

            if (Light != null)
                prim["light"] = Light.GetOSD();

            if (LightMap != null)
                prim["light_image"] = LightMap.GetOSD();

            if (Flexible != null)
                prim["flex"] = Flexible.GetOSD();

            if (Sculpt != null)
                prim["sculpt"] = Sculpt.GetOSD();

            if (RenderMaterials != null)
                prim["render_material"] = GetRenderMaterialsOSD(RenderMaterials);

            // LLExtendedMeshParams::asLLSD: a map holding "flags" as an LLSD integer
            if (ExtendedMeshFlags != 0)
                prim["extended_mesh"] = new OSDMap(1) { ["flags"] = OSD.FromInteger((int)ExtendedMeshFlags) };

            return prim;
        }

        public static Primitive FromOSD(OSD osd)
        {
            Primitive prim = new Primitive();
            PopulateFromOSD(prim, osd);
            return prim;
        }

        /// <summary>
        /// Populates an existing Primitive (or subclass) instance from an OSD map.
        /// Called by FromOSD and Avatar.FromOSD to avoid reflection-based field copying.
        /// </summary>
        internal static void PopulateFromOSD(Primitive prim, OSD osd)
        {
            if (!(osd is OSDMap map))
                return;

            // Local helpers
            T GetOrDefault<T>(OSDMap? m, string key, Func<OSD, T> conv, T def)
            {
                if (m == null) return def;
                if (m.TryGetValue(key, out OSD val) && val != null)
                {
                    try { return conv(val); }
                    catch { return def; }
                }
                return def;
            }

            OSDMap? GetMap(OSDMap? m, string key)
            {
                if (m == null) return null;
                if (m.TryGetValue(key, out OSD val) && val is OSDMap om)
                    return om;
                return null;
            }

            // Construct construction data safely
            ConstructionData data = new ConstructionData();

            OSDMap? volume = GetMap(map, "volume");
            OSDMap? path = GetMap(volume, "path");
            OSDMap? profile = GetMap(volume, "profile");

            data.profileCurve = 0;
            data.Material = GetOrDefault(map, "material", o => (Material)o.AsInteger(), (Material)0);
            data.PCode = GetOrDefault(map, "pcode", o => (PCode)o.AsInteger(), (PCode)0);
            data.State = GetOrDefault(map, "state", o => (byte)o.AsInteger(), (byte)0);

            data.PathBegin = GetOrDefault(path, "begin", o => (float)o.AsReal(), 0f);
            data.PathCurve = GetOrDefault(path, "curve", o => (PathCurve)o.AsInteger(), PathCurve.Line);
            data.PathEnd = GetOrDefault(path, "end", o => (float)o.AsReal(), 0f);
            data.PathRadiusOffset = GetOrDefault(path, "radius_offset", o => (float)o.AsReal(), 0f);
            data.PathRevolutions = GetOrDefault(path, "revolutions", o => (float)o.AsReal(), 1f);
            data.PathScaleX = GetOrDefault(path, "scale_x", o => (float)o.AsReal(), 1f);
            data.PathScaleY = GetOrDefault(path, "scale_y", o => (float)o.AsReal(), 1f);
            data.PathShearX = GetOrDefault(path, "shear_x", o => (float)o.AsReal(), 0f);
            data.PathShearY = GetOrDefault(path, "shear_y", o => (float)o.AsReal(), 0f);
            data.PathSkew = GetOrDefault(path, "skew", o => (float)o.AsReal(), 0f);
            data.PathTaperX = GetOrDefault(path, "taper_x", o => (float)o.AsReal(), 0f);
            data.PathTaperY = GetOrDefault(path, "taper_y", o => (float)o.AsReal(), 0f);
            data.PathTwist = GetOrDefault(path, "twist", o => (float)o.AsReal(), 0f);
            data.PathTwistBegin = GetOrDefault(path, "twist_begin", o => (float)o.AsReal(), 0f);

            data.ProfileBegin = GetOrDefault(profile, "begin", o => (float)o.AsReal(), 0f);
            data.ProfileEnd = GetOrDefault(profile, "end", o => (float)o.AsReal(), 1f);
            data.ProfileHollow = GetOrDefault(profile, "hollow", o => (float)o.AsReal(), 0f);
            data.ProfileCurve = GetOrDefault(profile, "curve", o => (ProfileCurve)o.AsInteger(), ProfileCurve.Circle);
            data.ProfileHole = GetOrDefault(profile, "hole", o => (HoleType)o.AsInteger(), (HoleType)0);

            prim.PrimData = data;

            // Flags
            if (GetOrDefault(map, "phantom", o => o.AsBoolean(), false))
                prim.Flags |= PrimFlags.Phantom;
            if (GetOrDefault(map, "physical", o => o.AsBoolean(), false))
                prim.Flags |= PrimFlags.Physics;
            if (GetOrDefault(map, "shadows", o => o.AsBoolean(), false))
                prim.Flags |= PrimFlags.CastShadows;

            // Identifiers
            prim.ID = GetOrDefault(map, "id", o => o.AsUUID(), UUID.Zero);
            prim.LocalID = GetOrDefault(map, "localid", o => o.AsUInteger(), 0u);
            prim.ParentID = GetOrDefault(map, "parentid", o => o.AsUInteger(), 0u);

            // Transform
            if (map.TryGetValue("position", out OSD posOsd) && posOsd is OSDArray posArr)
            {
                try { prim.Position = posArr.AsVector3(); } catch { prim.Position = Vector3.Zero; }
            }

            if (map.TryGetValue("rotation", out OSD rotOsd) && rotOsd is OSDArray rotArr)
            {
                try { prim.Rotation = rotArr.AsQuaternion(); } catch { prim.Rotation = Quaternion.Identity; }
            }

            if (map.TryGetValue("scale", out OSD sclOsd) && sclOsd is OSDArray sclArr)
            {
                try { prim.Scale = sclArr.AsVector3(); } catch { prim.Scale = Vector3.One; }
            }

            // Optional nested data
            if (map.TryGetValue("flex", out OSD flexOsd) && flexOsd != null)
                prim.Flexible = FlexibleData.FromOSD(flexOsd);

            if (map.TryGetValue("light", out OSD lightOsd) && lightOsd != null)
                prim.Light = LightData.FromOSD(lightOsd);

            if (map.TryGetValue("light_image", out OSD lightImgOsd) && lightImgOsd != null)
                prim.LightMap = LightImage.FromOSD(lightImgOsd);

            if (map.TryGetValue("sculpt", out OSD sculptOsd) && sculptOsd != null)
                prim.Sculpt = SculptData.FromOSD(sculptOsd);

            if (map.TryGetValue("render_material", out OSD renderMatOsd) && renderMatOsd is OSDArray renderMatArr)
                prim.RenderMaterials = RenderMaterialsFromOSD(renderMatArr);

            if (map.TryGetValue("extended_mesh", out OSD extMeshOsd) && extMeshOsd is OSDMap extMeshMap
                && extMeshMap.TryGetValue("flags", out OSD extMeshFlags))
                prim.ExtendedMeshFlags = extMeshFlags.AsUInteger();

            if (map.TryGetValue("textures", out OSD texOsd) && texOsd != null)
                prim.Textures = TextureEntry.FromOSD(texOsd);

            if (map.TryGetValue("texture_anim", out OSD animOsd) && animOsd != null)
                prim.TextureAnim = TextureAnimation.FromOSD(animOsd);

            // Properties
            prim.Properties = new ObjectProperties();
            string name = GetOrDefault(map, "name", o => o.AsString(), string.Empty);
            if (!string.IsNullOrEmpty(name)) prim.Properties.Name = name;
            string desc = GetOrDefault(map, "description", o => o.AsString(), string.Empty);
            if (!string.IsNullOrEmpty(desc)) prim.Properties.Description = desc;
        }

        public int SetExtraParamsFromBytes(byte[] data, int pos)
        {
            int i = pos;
            int totalLength = 1;

            if (data.Length == 0 || pos >= data.Length)
                return 0;

            byte extraParamCount = data[i++];

            for (int k = 0; k < extraParamCount; k++)
            {
                ExtraParamType type = (ExtraParamType)Utils.BytesToUInt16(data, i);
                i += 2;

                uint paramLength = Utils.BytesToUInt(data, i);
                i += 4;

                if (type == ExtraParamType.Flexible)
                    Flexible = new FlexibleData(data, i);
                else if (type == ExtraParamType.Light)
                    Light = new LightData(data, i);
                else if (type == ExtraParamType.LightImage)
                    LightMap = new LightImage(data, i);
                else if (type == ExtraParamType.Sculpt || type == ExtraParamType.Mesh)
                    Sculpt = new SculptData(data, i);
                else if (type == ExtraParamType.ExtendedMesh)
                {
                    ExtendedMeshFlags = Utils.BytesToUInt(data, i);
                }
                else if (type == ExtraParamType.RenderMaterial)
                {
                    RenderMaterials = ParseRenderMaterials(data, i, (int)paramLength);
                }
                else if (type == ExtraParamType.ReflectionProbe)
                {
                    ReflectionProbe = new ReflectionProbeData(data, i);
                }

                i += (int)paramLength;
                totalLength += (int)paramLength + 6;
            }

            return totalLength;
        }

        /// <summary>
        /// Decodes a render material parameter: a count, then for each entry a face index and the
        /// material asset ID (LLRenderMaterialParams::unpack)
        /// </summary>
        internal static Dictionary<int, UUID> ParseRenderMaterials(byte[] data, int pos, int length)
        {
            const int entrySize = 1 + 16;
            var materials = new Dictionary<int, UUID>();
            if (length < 1 || pos + length > data.Length) return materials;

            int count = data[pos];
            for (int e = 0; e < count && 1 + (e + 1) * entrySize <= length; e++)
            {
                int entry = pos + 1 + e * entrySize;
                materials[data[entry]] = new UUID(data, entry + 1);
            }
            return materials;
        }

        /// <summary>Most entries a render material parameter carries; the viewer caps it so the parameter stays
        /// within 255 bytes (1 + 14 * 17 = 239)</summary>
        internal const int MaxRenderMaterialEntries = 14;

        /// <summary>
        /// Encodes a render material parameter in the layout <see cref="ParseRenderMaterials"/> reads
        /// (LLRenderMaterialParams::pack): a count, then for each entry a face index and the material asset ID.
        /// Entries are written in face order; faces outside 0-255 cannot be encoded and are left out, and only
        /// the first <see cref="MaxRenderMaterialEntries"/> are written, as the viewer does.
        /// </summary>
        internal static byte[] GetRenderMaterialsBytes(IReadOnlyDictionary<int, UUID> materials)
        {
            const int entrySize = 1 + 16;
            var entries = new List<KeyValuePair<int, UUID>>(materials.Count);
            foreach (var entry in materials)
            {
                if (entry.Key >= 0 && entry.Key <= byte.MaxValue) entries.Add(entry);
            }
            entries.Sort((x, y) => x.Key.CompareTo(y.Key));
            var count = Math.Min(entries.Count, MaxRenderMaterialEntries);

            var bytes = new byte[1 + count * entrySize];
            bytes[0] = (byte)count;
            for (int e = 0; e < count; e++)
            {
                int pos = 1 + e * entrySize;
                bytes[pos] = (byte)entries[e].Key;
                entries[e].Value.ToBytes(bytes, pos + 1);
            }
            return bytes;
        }

        /// <summary>
        /// Render materials as OSD: an array with a map per face, in face order, holding the face index
        /// ("te_idx") and the material asset ID ("id"), the field names LLRenderMaterialParams packs
        /// </summary>
        internal static OSDArray GetRenderMaterialsOSD(IReadOnlyDictionary<int, UUID> materials)
        {
            var faces = new List<int>(materials.Keys);
            faces.Sort();
            var array = new OSDArray(faces.Count);
            foreach (var face in faces)
            {
                array.Add(new OSDMap(2)
                {
                    ["te_idx"] = OSD.FromInteger(face),
                    ["id"] = OSD.FromUUID(materials[face])
                });
            }
            return array;
        }

        /// <summary>
        /// Reads render materials written by <see cref="GetRenderMaterialsOSD"/>; entries that are not a map
        /// holding both fields are skipped
        /// </summary>
        internal static Dictionary<int, UUID> RenderMaterialsFromOSD(OSDArray array)
        {
            var materials = new Dictionary<int, UUID>(array.Count);
            foreach (var entry in array)
            {
                if (entry is OSDMap map && map.TryGetValue("te_idx", out OSD face) && map.TryGetValue("id", out OSD id))
                    materials[face.AsInteger()] = id.AsUUID();
            }
            return materials;
        }

        public byte[] GetExtraParamsBytes()
        {
            byte[]? flexible = null;
            byte[]? light = null;
            byte[]? lightmap = null;
            byte[]? sculpt = null;
            byte[]? extendedMesh = null;
            byte[]? renderMaterials = null;
            byte[]? reflectionProbe = null;
            byte[] buffer;
            int size = 1;
            int pos = 0;
            byte count = 0;

            if (Flexible != null)
            {
                flexible = Flexible.GetBytes();
                size += flexible.Length + 6;
                ++count;
            }
            if (Light != null)
            {
                light = Light.GetBytes();
                size += light.Length + 6;
                ++count;
            }
            if (LightMap != null)
            {
                lightmap = LightMap.GetBytes();
                size += lightmap.Length + 6;
                ++count;
            }
            if (Sculpt != null)
            {
                sculpt = Sculpt.GetBytes();
                size += sculpt.Length + 6;
                ++count;
            }
            if (ExtendedMeshFlags != 0)
            {
                // LLExtendedMeshParams::pack: a single U32 of flags
                extendedMesh = Utils.UIntToBytes(ExtendedMeshFlags);
                size += extendedMesh.Length + 6;
                ++count;
            }
            if (RenderMaterials != null)
            {
                renderMaterials = GetRenderMaterialsBytes(RenderMaterials);
                size += renderMaterials.Length + 6;
                ++count;
            }
            if (ReflectionProbe != null)
            {
                reflectionProbe = ReflectionProbe.GetBytes();
                size += reflectionProbe.Length + 6;
                ++count;
            }

            buffer = new byte[size];
            buffer[0] = count;
            ++pos;

            if (flexible != null)
            {
                Buffer.BlockCopy(Utils.UInt16ToBytes((ushort)ExtraParamType.Flexible), 0, buffer, pos, 2);
                pos += 2;

                Buffer.BlockCopy(Utils.UIntToBytes((uint)flexible.Length), 0, buffer, pos, 4);
                pos += 4;

                Buffer.BlockCopy(flexible, 0, buffer, pos, flexible.Length);
                pos += flexible.Length;
            }
            if (light != null)
            {
                Buffer.BlockCopy(Utils.UInt16ToBytes((ushort)ExtraParamType.Light), 0, buffer, pos, 2);
                pos += 2;

                Buffer.BlockCopy(Utils.UIntToBytes((uint)light.Length), 0, buffer, pos, 4);
                pos += 4;

                Buffer.BlockCopy(light, 0, buffer, pos, light.Length);
                pos += light.Length;
            }
            if (lightmap != null)
            {
                Buffer.BlockCopy(Utils.UInt16ToBytes((ushort)ExtraParamType.LightImage), 0, buffer, pos, 2);
                pos += 2;

                Buffer.BlockCopy(Utils.UIntToBytes((uint)lightmap.Length), 0, buffer, pos, 4);
                pos += 4;

                Buffer.BlockCopy(lightmap, 0, buffer, pos, lightmap.Length);
                pos += lightmap.Length;
            }
            if (sculpt != null)
            {
                if (Sculpt != null && Sculpt.Type == SculptType.Mesh)
                {
                    Buffer.BlockCopy(Utils.UInt16ToBytes((ushort)ExtraParamType.Mesh), 0, buffer, pos, 2);
                }
                else
                {
                    Buffer.BlockCopy(Utils.UInt16ToBytes((ushort)ExtraParamType.Sculpt), 0, buffer, pos, 2);
                }
                pos += 2;

                Buffer.BlockCopy(Utils.UIntToBytes((uint)sculpt.Length), 0, buffer, pos, 4);
                pos += 4;

                Buffer.BlockCopy(sculpt, 0, buffer, pos, sculpt.Length);
                pos += sculpt.Length;
            }
            if (extendedMesh != null)
            {
                Buffer.BlockCopy(Utils.UInt16ToBytes((ushort)ExtraParamType.ExtendedMesh), 0, buffer, pos, 2);
                pos += 2;

                Buffer.BlockCopy(Utils.UIntToBytes((uint)extendedMesh.Length), 0, buffer, pos, 4);
                pos += 4;

                Buffer.BlockCopy(extendedMesh, 0, buffer, pos, extendedMesh.Length);
                pos += extendedMesh.Length;
            }
            if (renderMaterials != null)
            {
                Buffer.BlockCopy(Utils.UInt16ToBytes((ushort)ExtraParamType.RenderMaterial), 0, buffer, pos, 2);
                pos += 2;

                Buffer.BlockCopy(Utils.UIntToBytes((uint)renderMaterials.Length), 0, buffer, pos, 4);
                pos += 4;

                Buffer.BlockCopy(renderMaterials, 0, buffer, pos, renderMaterials.Length);
                pos += renderMaterials.Length;
            }
            if (reflectionProbe != null)
            {
                Buffer.BlockCopy(Utils.UInt16ToBytes((ushort)ExtraParamType.ReflectionProbe), 0, buffer, pos, 2);
                pos += 2;

                Buffer.BlockCopy(Utils.UIntToBytes((uint)reflectionProbe.Length), 0, buffer, pos, 4);
                pos += 4;

                Buffer.BlockCopy(reflectionProbe, 0, buffer, pos, reflectionProbe.Length);
                pos += reflectionProbe.Length;
            }

            return buffer;
        }

        #endregion Public Methods

        #region Overrides

        public override bool Equals(object? obj)
        {
            return (obj is Primitive primitive) && this == primitive;
        }

        public bool Equals(Primitive? other)
        {
            if (ReferenceEquals(other, null)) return false;
            return this == other;
        }

        public override string ToString()
        {
            switch (PrimData.PCode)
            {
                case PCode.Prim:
                    return $"{Type} ({ID})";
                default:
                    return $"{PrimData.PCode} ({ID})";
            }
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = 17;

                // Construction and shape
                hash = (hash * 397) ^ PrimData.GetHashCode();

                // Transform
                hash = (hash * 397) ^ Position.GetHashCode();
                hash = (hash * 397) ^ Rotation.GetHashCode();
                hash = (hash * 397) ^ Scale.GetHashCode();
                hash = (hash * 397) ^ Velocity.GetHashCode();
                hash = (hash * 397) ^ Acceleration.GetHashCode();
                hash = (hash * 397) ^ AngularVelocity.GetHashCode();

                // Appearance / extras
                hash = (hash * 397) ^ ClickAction.GetHashCode();
                hash = (hash * 397) ^ (Flexible != null ? Flexible.GetHashCode() : 0);
                hash = (hash * 397) ^ (Light != null ? Light.GetHashCode() : 0);
                hash = (hash * 397) ^ (LightMap != null ? LightMap.GetHashCode() : 0);
                hash = (hash * 397) ^ (Sculpt != null ? Sculpt.GetHashCode() : 0);

                // Textures / animation / particles
                hash = (hash * 397) ^ (Textures != null ? Textures.GetHashCode() : 0);
                hash = (hash * 397) ^ TextureAnim.GetHashCode();
                hash = (hash * 397) ^ ParticleSys.GetHashCode();

                // Other attributes
                hash = (hash * 397) ^ Flags.GetHashCode();
                hash = (hash * 397) ^ TextColor.GetHashCode();
                hash = (hash * 397) ^ Sound.GetHashCode();
                hash = (hash * 397) ^ SoundRadius.GetHashCode();
                hash = (hash * 397) ^ SoundGain.GetHashCode();
                hash = (hash * 397) ^ (Text != null ? Text.GetHashCode() : 0);
                hash = (hash * 397) ^ (MediaURL != null ? MediaURL.GetHashCode() : 0);
                hash = (hash * 397) ^ (Properties != null ? Properties.OwnerID.GetHashCode() : 0);
                hash = (hash * 397) ^ ParentID.GetHashCode();
                hash = (hash * 397) ^ TreeSpecies.GetHashCode();

                return hash;
            }
        }

        #endregion Overrides

        #region Operators

        public static bool operator ==(Primitive? lhs, Primitive? rhs)
        {
            if (ReferenceEquals(lhs, rhs)) return true;
            if (lhs is null || rhs is null) return false;
            return lhs.ID == rhs.ID;
        }

        public static bool operator !=(Primitive? lhs, Primitive? rhs)
        {
            return !(lhs == rhs);
        }

        #endregion Operators

        #region Parameter Packing Methods

        public static ushort PackBeginCut(float beginCut)
        {
            return (ushort)Math.Round(beginCut / CUT_QUANTA);
        }

        public static ushort PackEndCut(float endCut)
        {
            return (ushort)(50000 - (ushort)Math.Round(endCut / CUT_QUANTA));
        }

        public static byte PackPathScale(float pathScale)
        {
            return (byte)(200 - (byte)Math.Round(pathScale / SCALE_QUANTA));
        }

        public static sbyte PackPathShear(float pathShear)
        {
            return (sbyte)Math.Round(pathShear / SHEAR_QUANTA);
        }

        /// <summary>
        /// Packs PathTwist, PathTwistBegin, PathRadiusOffset, and PathSkew
        /// parameters in to signed eight bit values
        /// </summary>
        /// <param name="pathTwist">Floating point parameter to pack</param>
        /// <returns>Signed eight bit value containing the packed parameter</returns>
        public static sbyte PackPathTwist(float pathTwist)
        {
            return (sbyte)Math.Round(pathTwist / SCALE_QUANTA);
        }

        public static sbyte PackPathTaper(float pathTaper)
        {
            return (sbyte)Math.Round(pathTaper / TAPER_QUANTA);
        }

        public static byte PackPathRevolutions(float pathRevolutions)
        {
            return (byte)Math.Round((pathRevolutions - 1f) / REV_QUANTA);
        }

        public static ushort PackProfileHollow(float profileHollow)
        {
            return (ushort)Math.Round(profileHollow / HOLLOW_QUANTA);
        }

        #endregion Parameter Packing Methods

        #region Parameter Unpacking Methods

        public static float UnpackBeginCut(ushort beginCut)
        {
            return (float)beginCut * CUT_QUANTA;
        }

        public static float UnpackEndCut(ushort endCut)
        {
            return (float)(50000 - endCut) * CUT_QUANTA;
        }

        public static float UnpackPathScale(byte pathScale)
        {
            return (float)(200 - pathScale) * SCALE_QUANTA;
        }

        public static float UnpackPathShear(sbyte pathShear)
        {
            return (float)pathShear * SHEAR_QUANTA;
        }

        /// <summary>
        /// Unpacks PathTwist, PathTwistBegin, PathRadiusOffset, and PathSkew
        /// parameters from signed eight bit integers to floating point values
        /// </summary>
        /// <param name="pathTwist">Signed eight bit value to unpack</param>
        /// <returns>Unpacked floating point value</returns>
        public static float UnpackPathTwist(sbyte pathTwist)
        {
            return (float)pathTwist * SCALE_QUANTA;
        }

        public static float UnpackPathTaper(sbyte pathTaper)
        {
            return (float)pathTaper * TAPER_QUANTA;
        }

        public static float UnpackPathRevolutions(byte pathRevolutions)
        {
            return (float)pathRevolutions * REV_QUANTA + 1f;
        }

        public static float UnpackProfileHollow(ushort profileHollow)
        {
            return (float)profileHollow * HOLLOW_QUANTA;
        }

        #endregion Parameter Unpacking Methods
    }
}
