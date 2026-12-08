/*
 * Copyright (c) 2025, Sjofn LLC.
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
using System.Net.Http;
using LibreMetaverse.StructuredData;

namespace LibreMetaverse
{
    /// <summary>
    /// Stores the Simulator Features provided by the SimulatorFeatures sim capability
    /// </summary>
    public class SimulatorFeatures
    {
        private OSDMap _featureMap = new OSDMap();
        private readonly Simulator _simulator;
        
        internal SimulatorFeatures(Simulator simulator)
        {
            _simulator = simulator;
        }
        
        /// <summary>
        /// True if the simulator runs Lua (SLua) scripts, so that a script can be written in Lua and compiled for the
        /// <see cref="ScriptCompileTarget.Luau"/> or <see cref="ScriptCompileTarget.LslLuau"/> targets
        /// </summary>
        public bool LuaScriptsEnabled => Has("LuaScriptsEnabled");

        /// <summary>
        /// True if the simulator supports real-time mirror ("hero probe") reflections on
        /// Reflection Probe objects that have their IsMirror flag set
        /// (<see cref="Primitive.ReflectionProbeData.IsMirror"/>). Matches the SL C++ viewer's own
        /// gate (LLHeroProbeManager::update checks this exact key).
        /// </summary>
        public bool MirrorsEnabled => Has("MirrorsEnabled");

        /// <summary>True if this simulator renders terrain using PBR (physically based) materials.</summary>
        public bool PBRTerrainEnabled => Has("PBRTerrainEnabled");

        /// <summary>True if this simulator supports PBR material swatches, not just legacy Blinn-Phong ones.</summary>
        public bool PBRMaterialSwatchEnabled => Has("PBRMaterialSwatchEnabled");

        /// <summary>True if this simulator supports UV transforms on PBR terrain materials.</summary>
        public bool PBRTerrainTransformsEnabled => Has("PBRTerrainTransformsEnabled");

        /// <summary>True if this simulator's GLTF/PBR rendering pipeline is enabled.</summary>
        public bool GLTFEnabled => Has("GLTFEnabled");

        /// <summary>
        /// Maximum triangle count permitted for an animated object (animesh) on this simulator, or
        /// 0 if the simulator hasn't advertised a limit. Nested under the "AnimatedObjects" map,
        /// matching LLViewerObject::getAnimatedObjectMaxTris.
        /// </summary>
        public int AnimatedObjectMaxTris =>
            (Get("AnimatedObjects") as OSDMap)?["AnimatedObjectMaxTris"].AsInteger() ?? 0;

        /// <summary>Maximum texture dimension (width/height, in pixels) this simulator allows, or 0 if unspecified.</summary>
        public int MaxTextureResolution => Get("MaxTextureResolution")?.AsInteger() ?? 0;

        /// <summary>True if this simulator advertises support for configurable physics shape types (box/prim/convex hull/etc.) on objects. Presence-only feature -- its value is a type list, not a boolean.</summary>
        public bool PhysicsShapeTypes => Get("PhysicsShapeTypes") != null;

        /// <summary>True if this simulator accepts mesh asset uploads.</summary>
        public bool MeshUploadEnabled => Has("MeshUploadEnabled");

        /// <summary>
        /// True if this simulator supports Bakes on Mesh (baked avatar textures applied to mesh
        /// attachments rather than only the system body). The wearable bake slots themselves
        /// (<see cref="BakeType"/>) are always present in this library; this flag only tells you
        /// whether the current region will actually honor them.
        /// </summary>
        public bool BakesOnMeshEnabled => Has("BakesOnMeshEnabled");

        /// <summary>True if this simulator supports dynamic pathfinding (LSL pathfinding functions, pathfinding characters/linksets).</summary>
        public bool DynamicPathfindingEnabled => Has("DynamicPathfindingEnabled");

        /// <summary>True if this simulator supports per-avatar hover height adjustment.</summary>
        public bool AvatarHoverHeightEnabled => Has("AvatarHoverHeightEnabled");

        /// <summary>Maximum number of material entries permitted per RenderMaterials transaction, or 0 if unspecified (the SL C++ viewer falls back to 50 in that case).</summary>
        public int MaxMaterialsPerTransaction => Get("MaxMaterialsPerTransaction")?.AsInteger() ?? 0;

        /// <summary>RenderMaterials capability request throttle, in requests per second, or 0 if unspecified (the SL C++ viewer falls back to 1 request/sec in that case).</summary>
        public double RenderMaterialsCapability => Get("RenderMaterialsCapability")?.AsReal() ?? 0d;

        /// <summary>This region's voice server backend (e.g. "webrtc" or "vivox"), or an empty string if unspecified.</summary>
        public string VoiceServerType => Get("VoiceServerType")?.AsString() ?? string.Empty;

        /// <summary>This region's simulator host name, or an empty string if unspecified.</summary>
        public string HostName => Get("HostName")?.AsString() ?? string.Empty;

        /// <summary>
        /// Returns true if Simulator Features has a given feature and corresponding true value
        /// </summary>
        /// <param name="feature"></param>
        /// <returns>true if feature exists and is true</returns>
        public bool Has(string feature)
        {
            return _featureMap.TryGetValue(feature, out var value) && value.AsBoolean();
        }

        /// <summary>
        /// Returns the value of a specified Simulator Feature
        /// </summary>
        /// <param name="feature"></param>
        /// <returns>Returns value of the specified Simulator Feature, null of not found.</returns>
        public OSD? Get(string feature)
        {
            return _featureMap.TryGetValue(feature, out var value) ? value : null;
        }

        /// <summary>
        /// Set SimulatorFeatures from <see cref="OSDMap"/>
        /// </summary>
        /// <param name="response"></param>
        /// <param name="responseData"></param>
        /// <param name="error"></param>
        /// <exception cref="ArgumentException">OSD type is not a map</exception>
        public void SetFeatures(HttpResponseMessage? response, byte[]? responseData, Exception? error)
        {
            if (error != null)
            {
                Logger.Warn($"Failed to retrieve simulator features. Error: {error.Message}", _simulator.Client);
                return;
            }
            if (response == null || !response.IsSuccessStatusCode)
            {
                Logger.Warn($"Failed to retrieve simulator features. Status: {(response == null ? "no response" : response.StatusCode.ToString())}", _simulator.Client);
                return;
            }
            if (responseData == null) return;
            OSD features = OSDParser.Deserialize(responseData);
            
            if (features.Type != OSDType.Map)
            {
                Logger.Warn($"Simulator Features response was not valid LLSD map", _simulator.Client);
                return;
            }
            _featureMap = (OSDMap)features;
        }
    }
}
