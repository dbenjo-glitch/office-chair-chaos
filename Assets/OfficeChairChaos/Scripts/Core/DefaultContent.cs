using UnityEngine;

namespace OCC
{
    /// <summary>
    /// Prototype tuning values from the design doc (section 3 and 6). All numbers are tuneable proposals.
    /// The editor setup writes these into assets; the runtime falls back to them if the registry is missing.
    /// </summary>
    public static class DefaultContent
    {
        public static void Fill(ContentRegistry r)
        {
            r.chairs.Clear(); r.characters.Clear(); r.wheels.Clear();
            foreach (var c in Chairs()) r.chairs.Add(c);
            foreach (var c in Characters()) r.characters.Add(c);
            foreach (var w in Wheels()) r.wheels.Add(w);
        }

        public static ChairDefinition[] Chairs()
        {
            var mesh = ScriptableObject.CreateInstance<ChairDefinition>();
            ApplyChair(mesh, "H01");
            var gaming = ScriptableObject.CreateInstance<ChairDefinition>();
            ApplyChair(gaming, "H02");
            var recliner = ScriptableObject.CreateInstance<ChairDefinition>();
            ApplyChair(recliner, "H03");
            var stool = ScriptableObject.CreateInstance<ChairDefinition>();
            ApplyChair(stool, "H04");
            return new[] { mesh, gaming, recliner, stool };
        }

        public static void ApplyChair(ChairDefinition c, string id)
        {
            c.id = id;
            switch (id)
            {
                case "H01":
                    c.name = c.displayName = "Mesh Office Chair";
                    c.blurb = "Balanced starter. Approachable steering, moderate footprint.";
                    c.mass = 90; c.supportRadius = 0.33f; c.casterCount = 5; c.comHeight = 0.55f;
                    c.pushImpulse = 70; c.pushInterval = 0.42f; c.softSpeed = 6f;
                    c.maxYawRate = 2.6f; c.steerGain = 8f; c.lateralGrip = 6f; c.rollResistance = 0.25f;
                    c.uprightTorque = 18f; c.seatHeight = 0.5f; c.bodyWidth = 0.7f; c.visualHeight = 1.15f;
                    c.placeholderColor = new Color(0.15f, 0.15f, 0.17f);
                    c.statPush = 3; c.statTurn = 3; c.statStability = 3; c.statMass = 3; c.visualYaw = 90f; c.impactEjectDeltaV = 2.6f;
                    break;
                case "H02":
                    c.name = c.displayName = "Gaming Chair";
                    c.blurb = "Straight-line specialist. Wider turns, a bit top heavy.";
                    c.mass = 98; c.supportRadius = 0.35f; c.casterCount = 5; c.comHeight = 0.62f;
                    c.pushImpulse = 76; c.pushInterval = 0.42f; c.softSpeed = 6.8f;
                    c.maxYawRate = 2.0f; c.steerGain = 6.5f; c.lateralGrip = 4.5f; c.rollResistance = 0.18f;
                    c.uprightTorque = 16f; c.seatHeight = 0.52f; c.bodyWidth = 0.75f; c.visualHeight = 1.4f;
                    c.placeholderColor = new Color(0.75f, 0.1f, 0.12f);
                    c.statPush = 4; c.statTurn = 2; c.statStability = 3; c.statMass = 3; c.visualYaw = 90f; c.impactEjectDeltaV = 2.6f;
                    break;
                case "H03":
                    c.name = c.displayName = "Cushioned Recliner";
                    c.blurb = "Heavy and stable on its wheeled platform. Slow to get going, hard to stop.";
                    c.mass = 140; c.supportRadius = 0.5f; c.casterCount = 6; c.comHeight = 0.5f;
                    c.pushImpulse = 118; c.pushInterval = 0.46f; c.softSpeed = 6.0f;
                    c.maxYawRate = 1.9f; c.steerGain = 6f; c.lateralGrip = 7f; c.rollResistance = 0.22f;
                    c.uprightTorque = 30f; c.seatHeight = 0.5f; c.bodyWidth = 1.0f; c.visualHeight = 1.2f; c.casterCut = 0.165f;
                    c.impactEjectDeltaV = 3.4f; c.ejectAngle = 58f;
                    c.placeholderColor = new Color(0.45f, 0.28f, 0.16f);
                    c.statPush = 2; c.statTurn = 1; c.statStability = 5; c.statMass = 5; c.visualYaw = 90f;
                    break;
                case "H04":
                    c.name = c.displayName = "Wooden Bar Stool";
                    c.blurb = "Expert balance challenge. Tall, narrow and twitchy, with a caster conversion.";
                    // Party Update stability pass (mirrors Data/Chairs/H04.asset). Still the twitchiest chair (fastest
                    // yaw, lowest tip angle), but no longer falls over on its own:
                    //  - supportRadius 0.30 -> 0.35 matches the model's moulded caster ring (~0.35 m on the diagonals).
                    //    4 diagonal casters leave 0.707 * r to the front/back/side edges: 0.21 -> 0.25 m.
                    //  - comHeight 0.68 -> 0.62. Static tip angle along an edge: 17 -> 22 deg (mesh chair: 26).
                    //  - uprightTorque 16 -> 22, ejectAngle 50 -> 52, ejectHoldTime 0.3 -> 0.35, tipWarnAngle 30 -> 26
                    //    (the wobble warning comes earlier, the eject a bit later).
                    //  - push-lean coupling: pushSideOffset 0.17 -> 0.09 (half the yaw kick per alternating push),
                    //    pushTiltLimit 40 -> 28, turnLeanAssist 0 -> 0.06 m, singleCasterAssist 0 -> 0.6.
                    c.mass = 80; c.supportRadius = 0.35f; c.casterCount = 4; c.comHeight = 0.62f;
                    c.pushImpulse = 64; c.pushInterval = 0.38f; c.softSpeed = 6.3f;
                    c.maxYawRate = 3.4f; c.steerGain = 10f; c.lateralGrip = 6f; c.rollResistance = 0.22f;
                    c.uprightTorque = 22f; c.seatHeight = 0.78f; c.bodyWidth = 0.55f; c.visualHeight = 1.0f;
                    c.characterLift = 0.18f; c.impactEjectDeltaV = 2.2f; c.ejectAngle = 52f;
                    c.tipWarnAngle = 26f; c.ejectHoldTime = 0.35f;
                    c.pushSideOffset = 0.09f; c.pushTiltLimit = 28f; c.turnLeanAssist = 0.06f; c.singleCasterAssist = 0.6f;
                    c.placeholderColor = new Color(0.6f, 0.42f, 0.22f);
                    c.statPush = 3; c.statTurn = 5; c.statStability = 1; c.statMass = 2;
                    break;
            }
        }

        public static CharacterDefinition[] Characters()
        {
            return new[]
            {
                Ch("C01", "The Agent", "Your friendly neighbourhood insurance agent. Always there. Clipboard always ready.", new Color(0.1f,0.6f,0.6f), new Color(0.85f,0.7f,0.55f), new Color(0.75f,0.65f,0.45f), 1f),
                Ch("C02", "Big Dave", "Belly out, buttons straining, tie loose. Unbothered.", Color.white, new Color(0.9f,0.72f,0.6f), new Color(0.4f,0.4f,0.45f), 1.5f),
                Ch("C03", "The Salaryman", "So tired. Black suit, loose tie, a heroic nap after every win.", new Color(0.08f,0.08f,0.1f), new Color(0.92f,0.8f,0.66f), new Color(0.08f,0.08f,0.1f), 1f),
                Ch("C04", "Ms. Chalk", "Schoolteacher. Pencil in her bun, a chameleon on her shoulder.", new Color(0.55f,0.3f,0.55f), new Color(0.95f,0.8f,0.7f), new Color(0.3f,0.25f,0.4f), 1f),
                Ch("C05", "Sir Roundtable", "An overweight knight in full armour. Mostly belly plate.", new Color(0.75f,0.77f,0.8f), new Color(0.9f,0.75f,0.62f), new Color(0.6f,0.62f,0.66f), 1.5f),
                Ch("C06", "The Sports Crashout", "Rugby player. The belt says LOSER. He disagrees.", new Color(0.1f,0.55f,0.25f), new Color(0.8f,0.6f,0.45f), Color.white, 1.1f),
                Ch("C07", "The Gamer", "Medium afro, blue headphones, zero chill.", new Color(0.95f,0.5f,0.1f), new Color(0.38f,0.24f,0.15f), new Color(0.15f,0.2f,0.35f), 1f),
            };
        }

        static CharacterDefinition Ch(string id, string n, string blurb, Color shirt, Color skin, Color pants, float belly)
        {
            var c = ScriptableObject.CreateInstance<CharacterDefinition>();
            c.id = id; c.name = c.displayName = n; c.blurb = blurb; c.shirtColor = shirt; c.skinColor = skin; c.pantsColor = pants; c.bellyScale = belly;
            c.modelYaw = id == "C04" ? 0f : 90f; // Tripo exports face different ways (mirrors Data/Characters/C0x.asset)
            switch (id) // seated model height per body type (mirrors Data/Characters/C0x.asset)
            {
                case "C01": c.seatedHeight = 1.30f; break;
                case "C02": c.seatedHeight = 1.34f; break;
                case "C03": c.seatedHeight = 1.24f; break;
                case "C04": c.seatedHeight = 1.18f; break;
                case "C05": c.seatedHeight = 1.36f; break;
                case "C06": c.seatedHeight = 1.34f; break;
                case "C07": c.seatedHeight = 1.26f; break;
            }
            return c;
        }

        public static WheelDefinition[] Wheels()
        {
            return new[]
            {
                W("W03", "Classic Plastic", "Plastic casters that squeak and leave skid dust on hard turns.", 0, new Color(0.08f,0.08f,0.08f), Color.black, false, Color.clear, new Color(0.45f,0.45f,0.45f,0.7f), WheelShape.Ball),
                W("W01", "Neon", "Glowing wheels with a light trail. Visual only.", 300, new Color(0.05f,0.2f,0.25f), new Color(0f,2.5f,3f), true, new Color(0f,0.9f,1f,0.9f), new Color(0.2f,1f,1f,0.8f), WheelShape.Disc),
                W("W06", "Snail", "Little snails pull you along. Leaves a (purely decorative) slime trail.", 300, new Color(0.85f,0.55f,0.2f), Color.black, true, new Color(0.5f,1f,0.3f,0.6f), new Color(0.5f,1f,0.3f,0.7f), WheelShape.Shell),
                W("W02", "Pirate Ship", "Ship's wheels that throw sea spray on hard turns.", 500, new Color(0.45f,0.28f,0.12f), Color.black, false, Color.clear, new Color(0.4f,0.7f,1f,0.8f), WheelShape.Ship),
                W("W04", "Hoverboard", "Tiny hoverboards for wheels. They glow. They do not hover.", 500, new Color(0.5f,0.2f,0.9f), new Color(0.6f,0.2f,1.5f), false, Color.clear, new Color(0.8f,0.5f,1f,0.8f), WheelShape.Board),
                W("W05", "Spin Critter", "An original spiky ball critter that curls up and spins. Kicks up stars.", 800, new Color(0.1f,0.35f,0.9f), new Color(0f,0.1f,0.4f), false, Color.clear, new Color(1f,0.9f,0.2f,0.9f), WheelShape.Ball),
                W("W07", "Gravity", "Tiny drifting particles and a ripple. COSMETIC in standard matches. Real zero-gravity rules are a pending design decision.", 800, new Color(0.85f,0.85f,1f), new Color(0.6f,0.6f,1.6f), false, Color.clear, new Color(0.8f,0.8f,1f,0.8f), WheelShape.Ball, true),
            };
        }

        static WheelDefinition W(string id, string n, string blurb, int price, Color wheel, Color emissive, bool trail, Color trailColor, Color particle, WheelShape shape, bool floaty = false)
        {
            var w = ScriptableObject.CreateInstance<WheelDefinition>();
            w.id = id; w.name = w.displayName = n; w.blurb = blurb; w.price = price; w.wheelColor = wheel; w.emissive = emissive;
            w.trail = trail; w.trailColor = trailColor; w.particleColor = particle; w.shape = shape; w.floatyParticles = floaty;
            if (id == "W07") w.note = "COSMETIC PREVIEW - zero gravity is an unresolved design decision";
            switch (id) // model size relative to the moulded caster (mirrors Data/Wheels/W0x.asset; W03 keeps the 1.6 default)
            {
                case "W01": w.modelSize = 1.3f; break;
                case "W02": w.modelSize = 1.5f; break;
                case "W04": w.modelSize = 0.8f; break; // flat board, fitted by height: keep the asset value (1.4 overlaps the boards)
                case "W05": w.modelSize = 1.4f; break;
                case "W06": w.modelSize = 1.25f; break;
                case "W07": w.modelSize = 1.3f; break;
            }
            return w;
        }
    }
}
