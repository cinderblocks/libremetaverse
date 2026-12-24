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
    /// Attribute class that allows extra attributes to be attached to ENUMs
    /// </summary>
    public class EnumInfoAttribute : Attribute
    {
        /// <summary>Text used when presenting ENUM to user</summary>
        public string Text = string.Empty;

        /// <summary>Default initializer</summary>
        public EnumInfoAttribute() { }

        /// <summary>Text used when presenting ENUM to user</summary>
        public EnumInfoAttribute(string text)
        {
            Text = text;
        }
    }

    /// <summary>
    /// The different types of grid assets
    /// </summary>
    public enum AssetType : sbyte
    {
        /// <summary>Unknown asset type</summary>
        [EnumInfo(Text = "invalid")]
        Unknown = -1,
        /// <summary>Texture asset, stores in JPEG2000 J2C stream format</summary>
        [EnumInfo (Text = "texture")]
        Texture = 0,
        /// <summary>Sound asset</summary>
        [EnumInfo(Text = "sound")]
        Sound = 1,
        /// <summary>Calling card for another avatar</summary>
        [EnumInfo(Text = "callcard")]
        CallingCard = 2,
        /// <summary>Link to a location in world</summary>
        [EnumInfo(Text = "landmark")]
        Landmark = 3,
        // <summary>Legacy script asset, you should never see one of these</summary>
        [Obsolete("No longer used")]
        [EnumInfo(Text = "script")]
        Script = 4,
        /// <summary>Collection of textures and parameters that can be worn by an avatar</summary>
        [EnumInfo(Text = "clothing")]
        Clothing = 5,
        /// <summary>Primitive that can contain textures, sounds, scripts and more</summary>
        [EnumInfo(Text = "object")]
        Object = 6,
        /// <summary>Notecard asset</summary>
        [EnumInfo(Text = "notecard")]
        Notecard = 7,
        /// <summary>Holds a collection of inventory items. "Category" in the Linden viewer</summary>
        [EnumInfo(Text = "category")]
        Folder = 8,
        /// <summary>Linden scripting language script</summary>
        [EnumInfo(Text = "lsltext")]
        LSLText = 10,
        /// <summary>LSO bytecode for a script</summary>
        [EnumInfo(Text = "lslbyte")]
        LSLBytecode = 11,
        /// <summary>Uncompressed TGA texture</summary>
        [EnumInfo(Text = "txtr_tga")]
        TextureTGA = 12,
        /// <summary>Collection of textures and shape parameters that can be worn</summary>
        [EnumInfo(Text = "bodypart")]
        Bodypart = 13,
        /// <summary>Uncompressed sound</summary>
        [EnumInfo(Text = "snd_wav")]
        SoundWAV = 17,
        /// <summary>Uncompressed TGA non-square image, not to be used as a texture</summary>
        [EnumInfo(Text = "img_tga")]
        ImageTGA = 18,
        /// <summary>Compressed JPEG non-square image, not to be used as a texture</summary>
        [EnumInfo(Text = "jpeg")]
        ImageJPEG = 19,
        /// <summary>Animation</summary>
        [EnumInfo(Text = "animatn")]
        Animation = 20,
        /// <summary>Sequence of animations, sounds, chat, and pauses</summary>
        [EnumInfo(Text = "gesture")]
        Gesture = 21,
        /// <summary>Simstate file</summary>
        [EnumInfo(Text = "simstate")]
        Simstate = 22,
        /// <summary>Asset is a link to another inventory item</summary>
        [EnumInfo(Text = "link")]
        Link = 24,
        /// <summary>Asset is a link to another inventory folder</summary>
        [EnumInfo(Text = "link_f")]
        LinkFolder = 25,
        /// <summary>Linden mesh format</summary>
        [EnumInfo(Text = "mesh")]
        Mesh = 49,
        /// <summary>widget?</summary>
        [EnumInfo(Text = "widget")]
        Widget = 40,
        /// <summary>Person?</summary>
        [EnumInfo(Text = "person")]
        Person = 45,
        /// <summary> Settings blob </summary>
        [EnumInfo(Text = "settings")]
        Settings = 56,
        /// <summary> Render material </summary>
        [EnumInfo(Text = "material")]
        Material = 57,
    }

    /// <summary>
    /// The different types of folder.
    /// </summary>
    public enum FolderType : sbyte
    {
        /// <summary>None folder type</summary>
        None = -1,
        /// <summary>Texture folder type</summary>
        [EnumInfo(Text = "Textures")]
        Texture = 0,
        /// <summary>Sound folder type</summary>
        [EnumInfo(Text = "Sounds")]
        Sound = 1,
        /// <summary>Calling card folder type</summary>
        [EnumInfo(Text = "Calling Cards")]
        CallingCard = 2,
        /// <summary>Landmark folder type</summary>
        [EnumInfo(Text = "Landmarks")]
        Landmark = 3,
        /// <summary>Clothing folder type</summary>
        [EnumInfo(Text = "Clothing")]
        Clothing = 5,
        /// <summary>Object folder type</summary>
        [EnumInfo(Text = "Objects")]
        Object = 6,
        /// <summary>Notecard folder type</summary>
        [EnumInfo(Text = "Notecards")]
        Notecard = 7,
        /// <summary>The root folder type</summary>
        [EnumInfo(Text = "My Inventory")]
        Root = 8,
        /// <summary>Non-conformant OpenSim root folder type</summary>
        [Obsolete("No longer used, please use FolderType.Root")]
        OldRoot = 9,
        /// <summary>LSLText folder</summary>
        [EnumInfo(Text = "Scripts")]
        LSLText = 10,
        /// <summary>Bodyparts folder</summary>
        [EnumInfo(Text = "Body Parts")]
        BodyPart = 13,
        /// <summary>Trash folder</summary>
        [EnumInfo(Text = "Trash")]
        Trash = 14,
        /// <summary>Snapshot folder</summary>
        [EnumInfo(Text = "Photo Album")]
        Snapshot = 15,
        /// <summary>Lost And Found folder</summary>
        [EnumInfo(Text = "Lost And Found")]
        LostAndFound = 16,
        /// <summary>Animation folder</summary>
        [EnumInfo(Text = "Animations")]
        Animation = 20,
        /// <summary>Gesture folder</summary>
        [EnumInfo(Text = "Gestures")]
        Gesture = 21,
        /// <summary>Favorites folder</summary>
        [EnumInfo(Text = "Favorites")]
        Favorites = 23,
        /// <summary>Ensemble beginning range</summary>
        EnsembleStart = 26,
        /// <summary>Ensemble ending range</summary>
        EnsembleEnd= 45,
        /// <summary>Current outfit folder</summary>
        [EnumInfo(Text = "Current Outfit")]
        CurrentOutfit = 46,
        /// <summary>Outfit folder</summary>
        [EnumInfo(Text = "New Outfit")]
        Outfit = 47,
        /// <summary>My outfits folder</summary>
        [EnumInfo(Text = "My Outfits")]
        MyOutfits = 48,
        /// <summary>Mesh folder</summary>
        [EnumInfo(Text = "Meshes")]
        Mesh = 49,
        /// <summary>Marketplace direct delivery inbox ("Received Items")</summary>
        [EnumInfo(Text = "Received Items")]
        Inbox = 50,
        /// <summary>Marketplace direct delivery outbox</summary>
        [EnumInfo(Text = "Merchant Outbox")]
        Outbox = 51,
        /// <summary>Basic root folder</summary>
        [EnumInfo(Text = "Basic Root")]
        BasicRoot = 52,
        /// <summary>Marketplace listings folder</summary>
        [EnumInfo(Text = "Marketplace Listings")]
        MarketplaceListings = 53,
        /// <summary>Marketplace stock folder</summary>
        [EnumInfo(Text = "New Stock")]
        MarketplaceStock = 54,
        /// <summary>Marketplace version. We *never* actually create folder of this type</summary>
        [EnumInfo(Text = "Marketplace Version")]
        MarketplaceVersion = 55,
        /// <summary>Settings folder</summary>
        [EnumInfo(Text = "Settings")]
        Settings = 56,
        /// <summary>Material folder</summary>
        [EnumInfo(Text = "Material")]
        Material = 57,
        /// <summary>Hypergrid Suitcase folder</summary>
        [EnumInfo(Text = "Suitcase")]
        Suitcase = 100
    }

    /// <summary>
    /// Inventory Item Types, eg Script, Notecard, Folder, etc
    /// </summary>
    public enum InventoryType : sbyte
    {
        /// <summary>Unknown</summary>
        Unknown = -1,
        /// <summary>Texture</summary>
        Texture = 0,
        /// <summary>Sound</summary>
        Sound = 1,
        /// <summary>Calling Card</summary>
        CallingCard = 2,
        /// <summary>Landmark</summary>
        Landmark = 3,
        /*
        /// <summary>Script</summary>
        [Obsolete("See LSL")] Script = 4,
        /// <summary>Clothing</summary>
        [Obsolete("See Wearable")] Clothing = 5,
        */
        /// <summary>Object, both single and coalesced</summary>
        Object = 6,
        /// <summary>Notecard</summary>
        Notecard = 7,
        /// <summary>An inventory folder (category); the same value as <see cref="Folder"/></summary>
        Category = 8,
        /// <summary>Folder</summary>
        Folder = 8,
        /// <summary>The root folder of an avatar's inventory</summary>
        RootCategory = 9,
        /// <summary>an LSL Script</summary>
        LSL = 10,
        /*
        /// <summary></summary>
        //[Obsolete("See LSL")] LSLBytecode = 11,
        /// <summary></summary>
        //[Obsolete("See Texture")] TextureTGA = 12,
        /// <summary></summary>
        //[Obsolete] Bodypart = 13,
        /// <summary></summary>
        //[Obsolete] Trash = 14,
         */
        /// <summary>A photo taken in-world and saved to inventory</summary>
        Snapshot = 15,
        /*
        /// <summary></summary>
        //[Obsolete] LostAndFound = 16,
         */
        /// <summary>An object worn as an attachment</summary>
        Attachment = 17,
        /// <summary>A wearable item (clothing or body part); superseded the separate obsolete
        /// Clothing and Bodypart types</summary>
        Wearable = 18,
        /// <summary>An animation</summary>
        Animation = 19,
        /// <summary>A gesture</summary>
        Gesture = 20,
        /// <summary>A mesh</summary>
        Mesh = 22,
        /// <summary>Widget</summary>
        Widget = 23,
        /// <summary>Person</summary>
        Person = 24,
        /// <summary>Settings</summary>
        Settings = 25,
        /// <summary>Render material</summary>
        Material = 26,
        /// <summary>glTF asset</summary>
        GLTF = 27,
        /// <summary>Binary glTF asset</summary>
        GLTFBin = 28,
    }

    /// <summary>
    /// Item Sale Status
    /// </summary>
    public enum SaleType : byte
    {
        /// <summary>Not for sale</summary>
        Not = 0,
        /// <summary>The original is for sale</summary>
        Original = 1,
        /// <summary>Copies are for sale</summary>
        Copy = 2,
        /// <summary>The contents of the object are for sale</summary>
        Contents = 3
    }

    /// <summary>
    /// Types of wearable assets
    /// </summary>
    public enum WearableType : byte
    {
        /// <summary>Body shape</summary>
        [EnumInfo(Text = "Shape")]
        Shape = 0,
        /// <summary>Skin textures and attributes</summary>
        [EnumInfo(Text = "Skin")]
        Skin,
        /// <summary>Hair</summary>
        [EnumInfo(Text = "Hair")]
        Hair,
        /// <summary>Eyes</summary>
        [EnumInfo(Text = "Eyes")]
        Eyes,
        /// <summary>Shirt</summary>
        [EnumInfo(Text = "Shirt")]
        Shirt,
        /// <summary>Pants</summary>
        [EnumInfo(Text = "Pants")]
        Pants,
        /// <summary>Shoes</summary>
        [EnumInfo(Text = "Shoes")]
        Shoes,
        /// <summary>Socks</summary>
        [EnumInfo(Text = "Socks")]
        Socks,
        /// <summary>Jacket</summary>
        [EnumInfo(Text = "Jacket")]
        Jacket,
        /// <summary>Gloves</summary>
        [EnumInfo(Text = "Gloves")]
        Gloves,
        /// <summary>Undershirt</summary>
        [EnumInfo(Text = "Undershirt")]
        Undershirt,
        /// <summary>Underpants</summary>
        [EnumInfo(Text = "Underpants")]
        Underpants,
        /// <summary>Skirt</summary>
        [EnumInfo(Text = "Skirt")]
        Skirt,
        /// <summary>Alpha mask to hide parts of the avatar</summary>
        [EnumInfo(Text = "Alpha")]
        Alpha,
        /// <summary>Tattoo</summary>
        [EnumInfo(Text = "Tattoo")]
        Tattoo,
        /// <summary>Physics</summary>
        [EnumInfo(Text = "Physics")]
        Physics,
        /// <summary>Universal</summary>
	    [EnumInfo(Text = "Universal")]
        Universal,
        /// <summary>Invalid wearable asset</summary>
        [EnumInfo(Text = "Invalid")]
        Invalid = 255
    }

    /// <summary>
    /// Helper extensions for EnumInfoAttribute
    /// </summary>
    public static class EnumInfoExtensions
    {
        /// <summary>
        /// Returns the <see cref="EnumInfoAttribute.Text"/> value for the given enum value if present; otherwise returns empty string.
        /// </summary>
        public static string GetText(this Enum value)
        {
            if (value == null) { return string.Empty; }
            var type = value.GetType();
            var name = Enum.GetName(type, value);
            if (name == null) { return string.Empty; }
#pragma warning disable IL2075 // Enum members are preserved by the trimmer; GetMember is safe here.
            var mem = type.GetMember(name);
#pragma warning restore IL2075
            if (mem.Length <= 0) { return string.Empty; }

            var attrs = mem[0].GetCustomAttributes(typeof(EnumInfoAttribute), false);
            if (attrs.Length > 0)
            {
                return ((EnumInfoAttribute)attrs[0]).Text ?? string.Empty;
            }
            return string.Empty;
        }
    }
}
