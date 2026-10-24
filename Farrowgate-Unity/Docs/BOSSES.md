# The twenty keepers of the Cuttings

Below the Old Arch the Rootbed has regrown the valley twenty times, each copy a
little further from the original. Every floor has a keeper. Each one is built around
one idea the player learns during the fight; none is a variation of another.

The world's tone: an abandoned farming valley, copied wrong. Things come in pairs that
do not quite match. Teal rootglass (the PORTAL ramp) marks what the Rootbed has
touched. Nothing here is a demon or a robot from elsewhere: it is all farm, mill,
chapel, rail yard and cave, grown strange.

Biomes: floors 1 to 4 the Windbreak (drained farmland), 5 to 8 the Orchard (grafted
trees, millpond, drowned chapel, reed fen), 9 to 12 the Yards (rust, raiders, smelter,
rail cut), 13 to 16 the Hollow (caves: silk, spores, still water, root tunnels), 17 to
19 the Threshold (worked stone, the hall of almanacs, the bare field), 20 the Rootbed.

Each entry gives: the look (silhouette, size, colours), the arena, the idea, the
phases, the opening the player can earn, and the rewards (ids only; the items
themselves are made elsewhere). Frame sizes are suggestions.

---

## 1. Old Harrow (done)
`old_harrow`, `HarrowBoss`. A combine harvester regrown together with a herd. Charges
that leave furrows; bait it into hay to stun it; burst a silo to bog it; in the last
phase it burns and the furrows are the safe ground.

## 2. The Tallyman, Keeper of the Count
`tallyman`, `TallymanBoss`, Crow Acres.

**Look.** A scarecrow three heads taller than the player, on stilt legs that end in
fence-post points. Wide flat-brimmed hat, a long coat made of ledger pages that
flutter, a sack head with one lit ember eye, an abacus of crow skulls strung across
the chest, and one arm that is a counting pole twice his height. Tall, narrow, with
the pole breaking the silhouette. Burlap, dark coat, bone, one ember. About 44 x 84 in
a 72 x 96 frame.

**Arena.** A crop field with five or six bare scarecrow posts, and crows on the fence.

**Idea: which one is counting?** He plants decoys on the posts: scarecrows that look
like him but with a dark eye. Every so often he bursts into crows and reappears as one
of the scarecrows. Only the real one's eye is lit, and it flares a moment before he
acts. Shooting a decoy bursts it into a small flock of slow homing crows.

**Phases.**
1. *The Count.* He points the pole and counts: marked circles walk toward the player
   one after another (1, 2, 3, the number shown), each going off in turn. Crow volley:
   a fan of slow homing shots. Swap places with a decoy every few attacks.
2. (60%) *Stilts.* He strides, and each stilt-plant sends a ring across the field with
   one gap in it. Decoys he has "counted" throw their own single shot when he does.
3. (25%) *The Final Tally.* He hops from post to post without pause; every figure in
   the field attacks together; the count runs to five.

**Opening.** Hit the real one within about a second and a half of a swap, before he
finishes counting to three: "MISCOUNTED", stunned for three seconds, all decoys fall.

**Rewards.** weapon `melee_long_count` (The Long Count, a polearm), set `crowkeeper`,
cosmetic `tally_hat`, material `tally_bead`.

## 3. Brood Sow Marrow, Mother of the Wallow
`brood_sow`, `BroodSowBoss`, The Sty Hollows.

**Look.** An enormous pale sow, wide and low, half sunk in mud. Tusks, tiny eyes, a
ridge of rootglass spines splitting her back, two rows of teats that glow teal. The
widest, lowest silhouette in the game: about 100 x 56 in a 120 x 80 frame. Pink-grey
hide, mud brown to the belly line, teal spines.

**Arena.** Churned mud with three or four wallows (dark round pools that slow anyone
in them, her included) and a broken sty fence.

**Idea: she goes under.** She burrows, and a moving mound follows the player; where
it stops she erupts. Her litter does the chasing while she is down.

**Phases.**
1. *Trample.* Short marked charges. Litters of three piglets (fast, weak rushers;
   never more than six alive).
2. (65%) *Under.* Burrow, track, erupt in a marked circle; she rears for a second and
   a half afterwards. Mud spray: an arc of clods that leave slowing pools.
3. (30%) *Farrowing.* She calls the litter home: every piglet that reaches her heals
   her a little, so they must be stopped first. Then frenzied double charges.

**Opening.** Her belly while she rears after an eruption (hits from the front do
1.6x). A charge that ends in a wallow leaves her stuck for two seconds.

**Rewards.** `shotgun_sowbelly` (Sowbelly), set `wallowhide`, cosmetic `tusk_mask`,
material `marrow_tusk`. Minion: `sow_piglet`.

## 4. The Weathervane, It Points at You
`weathervane`, `WeathervaneBoss`, Vane Hill.

**Look.** It does not move. A stone plinth in the middle of the field carries a tall
iron mast: spinning wind cups, a rooster-and-arrow vane as wide as a cart, a crown of
lightning rods, chains hanging to the ground. Tall and thin with a wide head: about
72 x 110 in a 96 x 128 frame. Blackened iron, verdigris, pale storm blue for the
charge that crawls on it.

**Arena.** A bare hilltop with four grounding rods near the corners.

**Idea: wind and lightning.** The vane swings to point (the arrow, streaks on the
ground and a rising whistle tell you where), then a gust pushes the player that way
for a few seconds (`pl.drift`). Lightning strikes marked lanes and circles. The tower
is armoured (hits do a third) except when it is grounded.

**Phases.**
1. *Gusts.* One gust at a time, then a cross of two lanes through the player.
2. (66%) *Squall.* The gust direction sweeps slowly round; lightning falls in a
   checkerboard of circles with safe squares between.
3. (33%) *Storm.* The wind never stops, only turns; ball lightning (slow orbs)
   spirals out of the crown and is carried by the wind.

**Opening.** After every strike one grounding rod is left crackling for four seconds.
Shoot it: the charge runs to earth through the tower, "GROUNDED", stunned, full
damage for three seconds.

**Rewards.** `energy_stormglass` (Stormglass), set `galvanic`, cosmetic `vane_crest`,
material `storm_cup`.

## 5. Grafter Wyle, Who Made Two Trees One
`grafter`, `GrafterBoss`, The Grafted Rows.

**Look.** A gaunt orchard-keeper in a beekeeper's veil, bound in grafting tape, who
walks on a three-legged orchard ladder as if it were his own legs. One arm ends in a
grafting knife as long as the player. Spidery and top-heavy: about 48 x 80 in an
80 x 96 frame. Pale tape, bark brown, moss green, teal sap at the joins.

**Arena.** Six great grafted trees in a rough ring (each a tree made of two kinds).
They are real trees: the player's melee can fell them.

**Idea: the trees are his.** He leaps from tree to tree (a shadow crosses the ground,
he lands with a marked circle) and works from the canopy. Root lines run between the
trees he has visited: marked lanes that pulse.

**Phases.**
1. *Pruning.* Thrown knives from the canopy (fast marked lanes), a leap every few
   throws, a root line between his last two trees.
2. (60%) *Grafts.* He cuts husks out of the trunks (two or three grafted adds), and
   root lines now link three trees in a triangle.
3. (28%) *On the ground.* Every remaining tree is linked and the web pulses in turns;
   he comes down and fights with knife dashes (marked lanes he follows himself).

**Opening.** Fell the tree he is perched in: he comes down with it, stunned for four
seconds. Fewer trees also means fewer root lines later. He will not perch in a stump.

**Rewards.** `melee_second_opinion` (Second Opinion, a grafting knife), set
`orchardist`, cosmetic `grafters_veil`, material `graft_tape`.

## 6. The Millpond Leech, What the Wheel Brought Up
`leech`, `LeechBoss`, Millpond.

**Look.** A barrel-thick leech, slick black-green with a pale belly, a ring mouth of
rootglass teeth, and broken mill-wheel paddles lodged along its back. A fat arc when
it rears, a long low shape when it lunges: about 96 x 64 in a 128 x 80 frame.

**Arena.** A mill yard with three round ponds. It lives in the water and comes onto
land only to feed.

**Idea: it comes up where the rings are.** Ripples spread on a pond a moment before
it surfaces there and lunges along a marked lane. On land it inhales: the player is
drawn toward the mouth (`pl.drift`) and then it spits what it swallowed.

**Phases.**
1. *Feeding.* Surface, lunge, slide back. A lunge that connects latches on and
   drains health until the player rolls free.
2. (62%) *Spawn.* Leechlings wriggle out of the ponds (small slow rushers, at most
   five). Slime trails behind its lunges slow whoever stands in them.
3. (30%) *High water.* The ponds spread (growing pools) until only islands are left;
   it surfaces from any water.

**Opening.** The mouth, wide open while it inhales: hits from the front do 1.8x, and
enough of them make it choke ("CHOKED", stunned, beached for three seconds).

**Rewards.** `smg_bloodletter` (Bloodletter), set `leechskin`, cosmetic `pond_hood`,
material `leech_tooth`. Minion: `leechling`.

## 7. Bell-Ringer Osk, He Still Keeps the Hours
`bellringer`, `BellringerBoss`, The Sunken Chapel.

**Look.** A huge hunched sexton with a cracked bronze bell strapped to his back like
a shell, cowl pulled down, a bell-rope wound round one arm with a hand-bell the size
of a barrel on the end. A round heavy back and one long swinging arm: about 72 x 80
in a 104 x 96 frame. Bronze, verdigris, wet grey cloth.

**Arena.** A flooded nave: broken pews, shallow water, a stone floor.

**Idea: the toll.** Each toll sends a ring across the floor with one gap in it. The
number of tolls is the hour, and the hour goes up. Between tolls he swings the
hand-bell in a wide marked arc around himself.

**Phases.**
1. *Matins.* Tolls of one, two, three rings, the gaps in different places.
2. (60%) *The peal.* Three bells fall from the dark (marked circles) and stay where
   they land; every toll makes each fallen bell send its own smaller ring. A fallen
   bell can be shot until it cracks and goes silent.
3. (25%) *Midnight.* Twelve tolls, quick, and then he charges.

**Opening.** The bell on his back: hits from behind do 1.5x. After the last toll of
any hour he is spent for three seconds.

**Rewards.** `melee_vespers` (Vespers, a bell hammer), set `sexton`, cosmetic
`ringers_cowl`, material `bell_bronze`.

## 8. The Wickerwife, She Weaves What She Loves
`wickerwife`, `WickerwifeBoss`, Wicker Fen.

**Look.** A tall woman woven from reeds: a cage for a ribcage with an ember burning
inside it, long woven arms that reach the ground, a crown of rushes, a skirt of
reeds that trails. Slender and swaying, with the glow at her centre: about 48 x 88 in
a 80 x 104 frame. Straw and reed green, dark gaps in the weave, one ember.

**Arena.** A fen clearing ringed with reed beds; stands of dry reeds grow where she
passes (obstacles that burn).

**Idea: weave and burn.** She weaves a cage around the player (a ring of wicker walls
that closes); cut a wall with melee or roll through the last gap before it shuts, or
she lights it. She throws brands that leave fire. Fire spreads to dry reeds, and she
is made of reeds.

**Phases.**
1. *Weaving.* Cages, brands, reed stands.
2. (60%) *Children.* Wicker dolls walk at the player and go up in flame where they
   reach him (at most four).
3. (30%) *Alight.* She is burning: faster, trailing fire, the ember bare (hits do
   1.5x), and her own health ticks away, so the fight will end one way or the other.

**Opening.** Lead her through her own fire: "ALIGHT", she panics for three seconds
and takes damage the whole time.

**Rewards.** `crossbow_kindling` (Kindling), set `wickerbound`, cosmetic `reed_crown`,
material `ember_heart`.

## 9. Gantry, The Yard Still Loads
`gantry`, `GantryBoss`, The Rust Yards.

**Look.** A rail crane. A cab with one lamp for an eye rides a rail along the top
edge of the arena; a long boom reaches out over the field, and from it hangs a cable
with a claw as big as the player. The cab is about 72 x 64; the boom and cable are
drawn by code as lines; the claw is its own piece (40 x 40, open and shut).
Safety yellow gone to rust, black hazard stripes, a white lamp.

**Arena.** A loading yard: painted bays on the ground, a few crates.

**Idea: the claw.** The cab is out of reach; the claw is the fight. It slams (marked
circles), it picks up crates and drops them where the player stands (they stay as
obstacles and cover), it sweeps the boom across the yard like a clock hand (a
rotating marked lane to step over or outrun).

**Phases.**
1. *Loading.* Slams and drops.
2. (62%) *Double shift.* A crate dropped on a painted bay bursts into raiders or
   scrap; the claw electrifies and drags a line of sparks.
3. (30%) *Emergency.* The lamp turns red, the boom sweeps almost without stopping,
   crates rain in threes.

**Opening.** After a slam the claw is stuck in the ground for two seconds: hits on it
do 1.6x (it is a `BossPart`). The cab takes half damage from shots at the top fence.

**Rewards.** `mg_yardmaster` (Yardmaster, a machine gun), set `gantryman`, cosmetic
`hard_hat`, material `gantry_lamp`.

## 10. Captain Sorrel Vane, Last Muster of the Windbreak
`captain`, `CaptainBoss`, Vane's Muster.

**Look.** A person, your size, and the first boss who fights the way you do. A long
militia coat, a wide hat with a weathervane arrow for a badge, a sabre in one hand and
a heavy revolver in the other. Drawn as her own sprite (not the player's layers):
about 20 x 34 in a 48 x 56 frame, with clear poses for aim, fire, reload, roll, dash,
guard. Wine red coat, brass, a white scarf.

**Arena.** A parade ground: sandbag lines, a flagpole, raider tents at the edges.

**Idea: a duel.** She has six shots and must reload. She rolls. She guards.

**Phases.**
1. *Six shots.* A thin aiming line, then a shot (three or four in a row), a roll
   away, and after the sixth a reload that leaves her open.
2. (62%) *Steel.* Dash-cuts along marked lanes. When she holds the sabre up in guard,
   bullets come straight back: wait, or get close and use melee. Two raiders answer
   her whistle.
3. (30%) *Muster.* Smoke pots (pools that hide but do not hurt), and "Volley!": a
   rank of riflemen at the fence fires a row of marked lanes with gaps.

**Opening.** The reload (hits do 1.5x) and the second after a dash that missed.

**Rewards.** `revolver_vanes_word` (Vane's Word), set `muster_captain`, cosmetic
`captains_hat`, material `vane_medal`. Minions: `raider` (if it does not exist yet,
summon `husk_shambler`).

## 11. The Furnace Choir, Three Mouths, One Fire
`furnace_choir`, `FurnaceChoirBoss`, The Smelt.

**Look.** A brick smelting furnace as wide as a house with three iron chimney-heads
on short necks, each a mask with a grille mouth that glows when it sings. It squats
at the top of the arena and does not walk. Body about 120 x 80; each head about
32 x 40 (lit and dark versions). Soot brick, black iron, orange-white fire.

**Arena.** A foundry floor with shallow slag channels cut into it.

**Idea: three heads that relight each other.** Each head has its own fire. Put one
out and it goes dark, but any head still lit will relight it in eight seconds. Put
all three out inside that time and the furnace door falls open on the core.

**Phases.**
1. *Solo.* The heads take turns: the left lobs slag (marked circles that leave fire),
   the middle sweeps a breath of flame (a turning lane), the right sprays embers.
2. (66%) *Harmony.* Two sing at once and the channels in the floor run hot in turn.
3. (33%) *Bellows.* It breathes in (the player is drawn toward it) and out (rings
   with gaps); relighting takes five seconds.

**Opening.** The core, exposed for six seconds when all three heads are dark at once.
Otherwise the body shrugs off most damage; the heads are what you shoot.

**Rewards.** `exp_chorister` (Chorister, a flame-thrower), set `smelter`, cosmetic
`choir_mask`, material `choir_slag`.

## 12. Switchback, Running Late Forever
`switchback`, `SwitchbackBoss`, Switchback Cut.

**Look.** A ghost locomotive: a boiler with a cowcatcher like a jaw, one lantern eye,
bone-white smoke, pulling three wagons. It is drawn as separate pieces (engine about
96 x 64 facing right, wagon about 80 x 56) so it can run in any of four directions
(the game mirrors left; give it an up and a down view too, or a three-quarter view
that reads both ways). Black iron, dull brass, pale smoke, a teal firebox.

**Arena.** A rail cut. There are no rails until it comes: a pair of teal gates opens
at the edges, track appears between them (a marked lane with a crossing bell), and
the train goes through. Two switch levers stand in the field.

**Idea: get off the line, then throw the points.** The train is only in the world
while it crosses. Between runs it pulls into the middle to take on water and vent
steam: that is when it can be hurt.

**Phases.**
1. *Timetable.* One line at a time, then a stop.
2. (60%) *Crossing.* Two lines at once that cross; wagons shed crates and barrels.
3. (30%) *Express.* Three quick lines making a triangle, and a whistle that rolls
   out as a ring.

**Opening.** Pull a lever while a line is marked: the points change, the train runs
into the buffers, "DERAILED", stunned for four seconds. A lever needs ten seconds
before it works again.

**Rewards.** `shotgun_cowcatcher` (Cowcatcher), set `signalman`, cosmetic
`conductors_cap`, material `switch_whistle`.

## 13. Queen Tessel, Every Thread Remembers
`tessel`, `TesselBoss`, The Loom Caves.

**Look.** A spider that is also a loom: an abdomen like a great shuttle strung with
warp threads, eight needle legs, and where the head should be a small white porcelain
doll's face. Wide and spiked: about 100 x 72 in a 128 x 96 frame. Bone white, black
lacquer, crimson thread.

**Arena.** A cave strung with threads; cocoons hang at the edges.

**Idea: the web is the arena.** Threads across the floor slow whoever crosses them,
and she runs along them at double speed. Melee cuts a thread. Cocoons hatch
spiderlings unless they are broken first (one in four holds something useful).

**Phases.**
1. *Warp.* Needle stabs (three marked circles in a row), new threads, a tether: a
   line that drags the player toward her until he rolls or cuts it.
2. (60%) *Weft.* She climbs out of sight and drops (a growing shadow, then a marked
   circle); while she is up she lays a grid of threads with gaps.
3. (28%) *Unravel.* She pulls the whole web in: every thread snaps toward her in
   turn, each one a lane.

**Opening.** Cut the thread she is standing on: she stumbles, stunned for three
seconds. Her abdomen from behind takes 1.5x.

**Rewards.** `sniper_red_widow` (Red Widow), set `silkstep`, cosmetic
`porcelain_mask`, material `tessel_silk`. Minion: `spiderling`.

## 14. The Sporefather, Breathe Deep
`sporefather`, `SporefatherBoss`, Sporefall.

**Look.** A mushroom the size of a barn that has learned to walk a little: a fat
pale stalk with a hollow that might be a face, a huge drooping cap like a hat pulled
low, glowing gills, bracket-fungus arms, root feet. A wide dome over a narrow body:
about 96 x 104 in a 128 x 128 frame. Bone and umber, sickly green glow.

**Arena.** A dim cavern. Puffballs grow around the floor; two or three patches of
lantern moss give clean air.

**Idea: the air.** Spore clouds (pools that poison) drift and thicken. Puffballs
burst into a cloud when shot or stepped near, so they can be set off early and from
a distance. Lantern moss is safe ground, and it moves.

**Phases.**
1. *Shedding.* He drops clouds, plants puffballs, and slams with a bracket arm.
2. (62%) *Fruiting.* Sporelings walk out of the puffballs (slow, burst into a cloud
   on death, at most five). Lines of mycelium between puffballs light up as lanes.
3. (30%) *Bloom.* The cap opens and it rains (many small marked circles); the whole
   floor slowly fills except the moss.

**Opening.** After a bloom he is spent for four seconds with the gills showing: hits
do 1.6x.

**Rewards.** `exp_mycelia` (Mycelia, a spore launcher), set `sporeskin`, cosmetic
`spore_cap`, material `father_spore`. Minion: `sporeling`.

## 15. Echo, It Learned You
`echo`, `EchoBoss`, The Still Water.

**Look.** You. A figure of black glass with a teal edge, standing on water so still
it is a mirror. It is drawn from the player's own character sheet, darkened, with
bright eyes (use `CharAnim` with the player's look and a dark tint), so it wears what
you wear and holds what you hold. In the last phase a cracked porcelain mask shows
through. Its own art is everything around it: glass shards, ripples, the afterimages.

**Arena.** A flooded cave floor with eight glass pillars.

**Idea: a mirror, then a memory.** At first it stands where you stand, reflected
through the centre of the arena, moves when you move, and fires when you fire, so
your own habits are what you are dodging.

**Phases.**
1. *Mirror.* Point reflection. Its shots copy your gun (rate and spread).
2. (62%) *Echoes.* Afterimages replay where you walked three seconds ago and hurt to
   touch: your own past chases you.
3. (30%) *Broken.* It stops copying and comes for you: blinks, shard volleys, and
   the echoes keep coming.

**Opening.** In the mirror phases, move so that its reflected path runs into a glass
pillar: it shatters the pillar and staggers, stunned for three seconds.

**Rewards.** `pistol_afterimage` (Afterimage), set `stillwater`, cosmetic
`mirror_mask`, material `still_shard`.

## 16. The Rootwyrm, The Floor Is Its Back
`rootwyrm`, `RootwyrmBoss`, Wyrm Runs.

**Look.** A serpent of root and bark: a head like a split log with four eyes and
rootglass teeth, a dozen plated segments with pale root hairs, a bulb at the tail.
Head about 48 x 48, segment about 32 x 32, drawn so segments overlap into a body
whichever way it turns (round, with top-down plating). Bark brown, bone, teal sap.

**Arena.** A wide tunnel floor with a few stone columns.

**Idea: a moving wall.** The head hunts and the body follows; the body is solid and
stops both feet and bullets. Three segments glow: those are soft.

**Phases.**
1. *Hunting.* It winds through the field, turning only so fast. Bite lunges.
2. (62%) *Coil.* It circles the player and tightens (the gap to roll through is where
   the tail has not yet arrived). It dives (segments go under in order) and erupts.
3. (30%) *Shedding.* It drops its last segments as slow crawling root-mines and,
   shorter and faster, leaves burning sap behind it.

**Opening.** Glowing segments take 1.5x, plates a third, the head full damage. When
it bites a column instead of the player it is stuck for three seconds.

**Rewards.** `melee_heartroot_lash` (Heartroot Lash, a whip), set `barkplate`,
cosmetic `wyrm_crest`, material `wyrm_scale`.

## 17. The Gatewright, Every Door Is His
`gatewright`, `GatewrightBoss`, The Mason's Stair.

**Look.** A mason built of his own work: a robed figure of stacked stone blocks with
a keystone for a head, a compass in one hand and a mallet in the other, and two
stone arches floating behind his shoulders like wings. Blocky and upright: about
64 x 88 in a 96 x 104 frame. Pale stone, slate robe, violet light in the joints.

**Arena.** A landing on a great stair: paving, a balustrade, half-built arches.

**Idea: doors.** He sets pairs of gates. Whatever goes in one comes out of the
other: his shots, and yours. He steps through them himself. He raises walls from the
paving (marked first, then solid for a while).

**Phases.**
1. *Setting out.* One pair of gates, walls, a mallet slam that sends a ring.
2. (62%) *Two doors.* Two pairs. He fires through a gate so the shot arrives from
   somewhere else (the far gate flares first).
3. (30%) *The stair turns.* Gates open under the player (marked circles that carry
   him across the arena into the next attack) and the floating arches orbit and fire.

**Opening.** Every gate has a keystone. Shoot it out and the pair collapses with a
backlash: stunned for three seconds. His own shot coming back through a gate into
him counts double.

**Rewards.** `energy_keystone` (Keystone), set `gatewright`, cosmetic `masons_hood`,
material `keystone`.

## 18. The Twin Almanacs, Dusk and Dawn Never Agree
`almanacs`, `AlmanacsBoss`, The Almanac Hall.

**Look.** Two robed readers, each holding a book as big as a door. Dawn has a gold
sun-disc for a head, with rays; Dusk an indigo crescent. They float a hand above the
floor. Each about 36 x 64 in a 64 x 80 frame; they must be told apart instantly by
shape as well as colour. Between them on the floor, an orrery dial.

**Arena.** A round hall: a painted floor that is half day and half night, shelves.

**Idea: only one of them is real at a time.** While the hall is in day, Dawn is
bright, attacks, and cannot be hurt, and Dusk is dim and can; at night the reverse.
The light turns on its own every twelve seconds, and striking the dial turns it at
once. They share one health bar.

**Phases.**
1. *Disagreement.* Dawn: turning beams (lanes from the centre) and flares. Dusk:
   crescent shots that curve, and wells that pull.
2. (60%) *Argument.* The one who is not vulnerable attacks twice as often; pages
   (small homing shots) fly from both books.
3. (30%) *Eclipse.* Both are real at once for the last third, and the floor
   alternates safe halves.

**Opening.** Turn the dial just as one of them begins a big attack: it fizzles,
"CONTRADICTED", and that twin is stunned for three seconds.

**Rewards.** `revolver_last_dawn` (Last Dawn), set `chronicler`, cosmetic
`sundial_circlet`, material `almanac_leaf`.

## 19. The Unsown, What Was Never Planted
`unsown`, `UnsownBoss`, The Unsown Field.

**Look.** A standing heap of pale seed husks with blank faces pressing out of it,
too many, none finished. Three sizes of the same creature, each its own drawing: the
great one about 88 x 88, the middle ones 52 x 52, the small ones 28 x 28. Chaff
white, dry ochre, hollow dark eyes; no teal at all, which is what makes it wrong.

**Arena.** A bare ploughed field, nothing in it.

**Idea: it comes apart and tries to come back together.** Damage splits it: the
great one into two, each of those into two more. Pieces of the same size that touch
for two seconds merge again and heal. It is dead when every piece is.

**Phases** (by total health).
1. *Whole.* Slams that send rings, and seed rain.
2. (66%) *Halves.* The two charge from opposite sides; where they meet is the danger.
3. (33%) *Chaff.* Four small ones swarm and plant seeds that sprout into spikes
   (marked circles) a few seconds later, while trying to find each other.

**Opening.** A piece caught between two others that are trying to merge through it
is stunned. Keep them apart and the fight gets shorter instead of longer.

**Rewards.** `exp_fallow` (Fallow), set `fallowfield`, cosmetic `husk_veil`,
material `unsown_seed`.

## 20. The First Arch, Where Every Copy Began
`first_arch`, `FirstArchBoss`, The Rootbed.

**Look.** The original gate: an arch of living root and old stone as tall as the
screen, a heart of teal light hanging in its span, two root arms that come out of
the ground wherever they like. It does not move. About 160 x 150, drawn in pieces
(arch, heart, an arm in a few poses). Old stone, pale root, the teal at its
brightest.

**Arena.** The Rootbed: a round floor of woven root, nothing else.

**Idea: everything you have learned.** Four phases. In each, the span shows a memory
and the arena briefly becomes that fight's rule: furrows and a charge across the
field; a toll with a gap in the ring; a wind with a direction; a pair of doors; a
reflection of yourself. Between memories it is itself: root arms that slam and
sweep, spikes that follow the player, and it copies the shots that hit it and sends
them back a moment later.

**Opening.** Surviving a memory leaves the heart bare for five seconds (hits do
double). At other times the heart is behind the roots and takes half.

**Rewards.** `energy_first_light` (First Light), set `rootbound`, cosmetic
`archborn`, material `first_root`.
