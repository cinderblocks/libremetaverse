/*
 * Copyright (c) 2006-2016, openmetaverse.co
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

using System.Collections.Frozen;
using System.Collections.Generic;

namespace LibreMetaverse
{
    /// <summary>
    /// pre-defined built in sounds
    /// </summary>
    // From http://wiki.secondlife.com/wiki/Client_sounds
    public static class Sounds
    {
        /// <summary>bell</summary>
        public static readonly UUID BELL_TING = new UUID("ed124764-705d-d497-167a-182cd9fa2e6c");

        /// <summary>click</summary>
        public static readonly UUID CLICK = new UUID("4c8c3c77-de8d-bde2-b9b8-32635e0fd4a6");

        /// <summary>female pain/damage sound</summary>
        public static readonly UUID HEALTH_REDUCTION_FEMALE = new UUID("219c5d93-6c09-31c5-fb3f-c5fe7495c115");

        /// <summary>male pain/damage sound</summary>
        public static readonly UUID HEALTH_REDUCTION_MALE = new UUID("e057c244-5768-1056-c37e-1537454eeb62");

        /// <summary>starting an instant message</summary>
        public static readonly UUID IM_START = new UUID("c825dfbc-9827-7e02-6507-3713d18916c1");

        /// <summary>incoming instant message</summary>
        public static readonly UUID INSTANT_MESSAGE_NOTIFICATION = new UUID("67cc2844-00f3-2b3c-b991-6418d01e1bb7");

        /// <summary>error beep</summary>
        public static readonly UUID INVALID_OPERATION = new UUID("4174f859-0d3d-c517-c424-72923dc21f65");

        /// <summary>typing</summary>
        public static readonly UUID KEYBOARD_LOOP = new UUID("5e191c7b-8996-9ced-a177-b2ac32bfea06");

        /// <summary>coins</summary>
        public static readonly UUID MONEY_REDUCTION_COINS = new UUID("77a018af-098e-c037-51a6-178f05877c6f");

        /// <summary>cash register bell</summary>
        public static readonly UUID MONEY_INCREASE_CASH_REGISTER_BELL = new UUID("104974e3-dfda-428b-99ee-b0d4e748d3a3");

        /// <summary>a disallowed keystroke</summary>
        public static readonly UUID NULL_KEYSTROKE = new UUID("2ca849ba-2885-4bc3-90ef-d4987a5b983a");

        /// <summary>generic object collision</summary>
        public static readonly UUID OBJECT_COLLISION = new UUID("be582e5d-b123-41a2-a150-454c39e961c8");

        /// <summary>rubber</summary>
        public static readonly UUID OBJECT_COLLISION_RUBBER = new UUID("212b6d1e-8d9c-4986-b3aa-f3c6df8d987d");

        /// <summary>plastic</summary>
        public static readonly UUID OBJECT_COLLISION_PLASTIC = new UUID("d55c7f3c-e1c3-4ddc-9eff-9ef805d9190e");

        /// <summary>flesh</summary>
        public static readonly UUID OBJECT_COLLISION_FLESH = new UUID("2d8c6f51-149e-4e23-8413-93a379b42b67");

        /// <summary>wood splintering?</summary>
        public static readonly UUID OBJECT_COLLISION_WOOD_SPLINTERING = new UUID("6f00669f-15e0-4793-a63e-c03f62fee43a");

        /// <summary>glass break</summary>
        public static readonly UUID OBJECT_COLLISION_GLASS_BREAK = new UUID("85cda060-b393-48e6-81c8-2cfdfb275351");

        /// <summary>metal clunk</summary>
        public static readonly UUID OBJECT_COLLISION_METAL_CLUNK = new UUID("d1375446-1c4d-470b-9135-30132433b678");

        /// <summary>whoosh</summary>
        public static readonly UUID OBJECT_CREATE_WHOOSH = new UUID("3c8fc726-1fd6-862d-fa01-16c5b2568db6");

        /// <summary>shake</summary>
        public static readonly UUID OBJECT_DELETE_SHAKE = new UUID("0cb7b00a-4c10-6948-84de-a93c09af2ba9");

        /// <summary>summon</summary>
        public static readonly UUID OBJECT_REZ = new UUID("f4a0660f-5446-dea2-80b7-6482a082803c");

        /// <summary>ding</summary>
        public static readonly UUID PIE_MENU_APPEAR_DING = new UUID("8eaed61f-92ff-6485-de83-4dcc938a478e");

        /// <summary>pie menu slice highlighted</summary>
        public static readonly UUID PIE_MENU_SLICE_HIGHLIGHT = new UUID("d9f73cf8-17b4-6f7a-1565-7951226c305d");

        /// <summary>pie menu slice highlighted, pitch variant 1</summary>
        public static readonly UUID PIE_MENU_SLICE_HIGHLIGHT1 = new UUID("f6ba9816-dcaf-f755-7b67-51b31b6233e5");

        /// <summary>pie menu slice highlighted, pitch variant 2</summary>
        public static readonly UUID PIE_MENU_SLICE_HIGHLIGHT2 = new UUID("7aff2265-d05b-8b72-63c7-dbf96dc2f21f");

        /// <summary>pie menu slice highlighted, pitch variant 3</summary>
        public static readonly UUID PIE_MENU_SLICE_HIGHLIGHT3 = new UUID("09b2184e-8601-44e2-afbb-ce37434b8ba1");

        /// <summary>pie menu slice highlighted, pitch variant 4</summary>
        public static readonly UUID PIE_MENU_SLICE_HIGHLIGHT4 = new UUID("bbe4c7fc-7044-b05e-7b89-36924a67593c");

        /// <summary>pie menu slice highlighted, pitch variant 5</summary>
        public static readonly UUID PIE_MENU_SLICE_HIGHLIGHT5 = new UUID("d166039b-b4f5-c2ec-4911-c85c727b016c");

        /// <summary>pie menu slice highlighted, pitch variant 6</summary>
        public static readonly UUID PIE_MENU_SLICE_HIGHLIGHT6 = new UUID("242af82b-43c2-9a3b-e108-3b0c7e384981");

        /// <summary>pie menu slice highlighted, pitch variant 7</summary>
        public static readonly UUID PIE_MENU_SLICE_HIGHLIGHT7 = new UUID("c1f334fb-a5be-8fe7-22b3-29631c21cf0b");

        /// <summary>camera shutter</summary>
        public static readonly UUID SNAPSHOT = new UUID("3d09f582-3851-c0e0-f5ba-277ac5c73fb4");

        /// <summary>teleport screen texture applied</summary>
        public static readonly UUID TELEPORT_TEXTURE_APPLY = new UUID("d7a9a565-a013-2a69-797d-5332baa1a947");

        /// <summary>thunder</summary>
        public static readonly UUID THUNDER = new UUID("e95c96a5-293c-bb7a-57ad-ce2e785ad85f");

        /// <summary>window closing</summary>
        public static readonly UUID WINDOW_CLOSE = new UUID("2c346eda-b60c-ab33-1119-b8941916a499");

        /// <summary>window opening</summary>
        public static readonly UUID WINDOW_OPEN = new UUID("c80260ba-41fd-8a46-768a-6bf236360e3a");

        /// <summary>zipper</summary>
        public static readonly UUID ZIPPER = new UUID("6cf2be26-90cb-2669-a599-f5ab7698225f");


        /// <summary>
        /// A frozen dictionary containing all pre-defined sounds
        /// </summary>
        /// <returns>A frozen dictionary containing the pre-defined sounds,
        /// where the key is the sounds ID, and the value is a string
        /// containing a name to identify the purpose of the sound</returns>
        public static FrozenDictionary<UUID, string> ToDictionary() => _dictionary;

        private static readonly FrozenDictionary<UUID, string> _dictionary =
            new[]
            {
                new KeyValuePair<UUID, string>(BELL_TING, nameof(BELL_TING)),
                new KeyValuePair<UUID, string>(CLICK, nameof(CLICK)),
                new KeyValuePair<UUID, string>(HEALTH_REDUCTION_FEMALE, nameof(HEALTH_REDUCTION_FEMALE)),
                new KeyValuePair<UUID, string>(HEALTH_REDUCTION_MALE, nameof(HEALTH_REDUCTION_MALE)),
                new KeyValuePair<UUID, string>(IM_START, nameof(IM_START)),
                new KeyValuePair<UUID, string>(INSTANT_MESSAGE_NOTIFICATION, nameof(INSTANT_MESSAGE_NOTIFICATION)),
                new KeyValuePair<UUID, string>(INVALID_OPERATION, nameof(INVALID_OPERATION)),
                new KeyValuePair<UUID, string>(KEYBOARD_LOOP, nameof(KEYBOARD_LOOP)),
                new KeyValuePair<UUID, string>(MONEY_REDUCTION_COINS, nameof(MONEY_REDUCTION_COINS)),
                new KeyValuePair<UUID, string>(MONEY_INCREASE_CASH_REGISTER_BELL, nameof(MONEY_INCREASE_CASH_REGISTER_BELL)),
                new KeyValuePair<UUID, string>(NULL_KEYSTROKE, nameof(NULL_KEYSTROKE)),
                new KeyValuePair<UUID, string>(OBJECT_COLLISION, nameof(OBJECT_COLLISION)),
                new KeyValuePair<UUID, string>(OBJECT_COLLISION_RUBBER, nameof(OBJECT_COLLISION_RUBBER)),
                new KeyValuePair<UUID, string>(OBJECT_COLLISION_PLASTIC, nameof(OBJECT_COLLISION_PLASTIC)),
                new KeyValuePair<UUID, string>(OBJECT_COLLISION_FLESH, nameof(OBJECT_COLLISION_FLESH)),
                new KeyValuePair<UUID, string>(OBJECT_COLLISION_WOOD_SPLINTERING, nameof(OBJECT_COLLISION_WOOD_SPLINTERING)),
                new KeyValuePair<UUID, string>(OBJECT_COLLISION_GLASS_BREAK, nameof(OBJECT_COLLISION_GLASS_BREAK)),
                new KeyValuePair<UUID, string>(OBJECT_COLLISION_METAL_CLUNK, nameof(OBJECT_COLLISION_METAL_CLUNK)),
                new KeyValuePair<UUID, string>(OBJECT_CREATE_WHOOSH, nameof(OBJECT_CREATE_WHOOSH)),
                new KeyValuePair<UUID, string>(OBJECT_DELETE_SHAKE, nameof(OBJECT_DELETE_SHAKE)),
                new KeyValuePair<UUID, string>(OBJECT_REZ, nameof(OBJECT_REZ)),
                new KeyValuePair<UUID, string>(PIE_MENU_APPEAR_DING, nameof(PIE_MENU_APPEAR_DING)),
                new KeyValuePair<UUID, string>(PIE_MENU_SLICE_HIGHLIGHT, nameof(PIE_MENU_SLICE_HIGHLIGHT)),
                new KeyValuePair<UUID, string>(PIE_MENU_SLICE_HIGHLIGHT1, nameof(PIE_MENU_SLICE_HIGHLIGHT1)),
                new KeyValuePair<UUID, string>(PIE_MENU_SLICE_HIGHLIGHT2, nameof(PIE_MENU_SLICE_HIGHLIGHT2)),
                new KeyValuePair<UUID, string>(PIE_MENU_SLICE_HIGHLIGHT3, nameof(PIE_MENU_SLICE_HIGHLIGHT3)),
                new KeyValuePair<UUID, string>(PIE_MENU_SLICE_HIGHLIGHT4, nameof(PIE_MENU_SLICE_HIGHLIGHT4)),
                new KeyValuePair<UUID, string>(PIE_MENU_SLICE_HIGHLIGHT5, nameof(PIE_MENU_SLICE_HIGHLIGHT5)),
                new KeyValuePair<UUID, string>(PIE_MENU_SLICE_HIGHLIGHT6, nameof(PIE_MENU_SLICE_HIGHLIGHT6)),
                new KeyValuePair<UUID, string>(PIE_MENU_SLICE_HIGHLIGHT7, nameof(PIE_MENU_SLICE_HIGHLIGHT7)),
                new KeyValuePair<UUID, string>(SNAPSHOT, nameof(SNAPSHOT)),
                new KeyValuePair<UUID, string>(TELEPORT_TEXTURE_APPLY, nameof(TELEPORT_TEXTURE_APPLY)),
                new KeyValuePair<UUID, string>(THUNDER, nameof(THUNDER)),
                new KeyValuePair<UUID, string>(WINDOW_CLOSE, nameof(WINDOW_CLOSE)),
                new KeyValuePair<UUID, string>(WINDOW_OPEN, nameof(WINDOW_OPEN)),
                new KeyValuePair<UUID, string>(ZIPPER, nameof(ZIPPER)),
            }.ToFrozenDictionary(p => p.Key, p => p.Value);
    }
}
