# Office Chair Chaos validation 2026-11-09 14:35:16

Mode: Edit mode: static checks only. Enter Play mode and run again for the runtime build checks.

**PASS 602  FAIL 0  WARN 9  INFO 81**

## Failures

| character | chair | wheel | check | value | detail |
|---|---|---|---|---|---|
| - | - | - | none | | |

## Warnings

| character | chair | wheel | check | value | detail |
|---|---|---|---|---|---|
| - | - | - | prop.d_trash_small.mesh.normals_uv | no uv0: Trashcan_Small1 |  |
| - | - | - | prop.d_trash_large.mesh.normals_uv | no uv0: Trashcan_Large |  |
| - | - | - | prop.d_boxes.mesh.normals_uv | no uv0: CardboardBoxes_4 |  |
| - | - | - | prop.d_bookcase.mesh.normals_uv | no uv0: BookCase_Single BookCase_RightDoor BookCase_LeftDoor |  |
| - | - | - | prop.d_lamp.mesh.normals_uv | no uv0: Light_Desk |  |
| - | - | - | prop.d_bottle.mesh.normals_uv | no uv0: WaterBottle_3 |  |
| - | - | - | prop.d_papers.mesh.normals_uv | no uv0: Debris_Papers_2 |  |
| - | - | - | prop.d_officechair.mesh.normals_uv | no uv0: OfficeChair |  |
| - | - | - | prop.d_plant_tall.mesh.normals_uv | no uv0: Houseplant_7 |  |

## All checks

| result | character | chair | wheel | check | value |
|---|---|---|---|---|---|
| PASS | - | - | - | registry.asset | Assets/OfficeChairChaos/Resources/OCC_Content.asset |
| INFO | - | - | - | registry.counts | chairs 4, characters 7, wheels 7, props 44 |
| PASS | - | - | - | registry.null_entries | chairs 0, characters 0, wheels 0 |
| PASS | - | - | - | registry.unique_chair_ids | 4 unique |
| PASS | - | - | - | registry.unique_character_ids | 7 unique |
| PASS | - | - | - | registry.unique_wheel_ids | 7 unique |
| PASS | - | - | - | registry.unique_prop_ids | 44 unique |
| PASS | - | - | - | registry.base_material | Universal Render Pipeline/Lit |
| PASS | - | H01 | - | chair.model | Assets/OfficeChairChaos/Models/H01.prefab |
| PASS | - | H01 | - | chair.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | H01 | - | chair.mesh.size | 44973 verts, 21116 tris |
| PASS | - | H01 | - | chair.mesh.readable | read/write on |
| PASS | - | H01 | - | chair.mesh.normals_uv | ok |
| PASS | - | H01 | - | chair.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | - | H01 | - | chair.texture.H01_albedo | 2048x2048 max 2048 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | - | H01 | - | chair.scale | uniform positive |
| PASS | - | H01 | - | chair.missing_scripts | 0 |
| PASS | - | H01 | - | chair.def.mass | 90.000 |
| PASS | - | H01 | - | chair.def.supportRadius | 0.330 |
| PASS | - | H01 | - | chair.def.casterCount | 5.000 |
| PASS | - | H01 | - | chair.def.comHeight | 0.550 |
| PASS | - | H01 | - | chair.def.seatHeight | 0.500 |
| PASS | - | H01 | - | chair.def.visualHeight | 1.150 |
| PASS | - | H01 | - | chair.def.pushImpulse | 70.000 |
| PASS | - | H01 | - | chair.def.pushInterval | 0.420 |
| PASS | - | H01 | - | chair.def.softSpeed | 6.000 |
| PASS | - | H01 | - | chair.def.maxYawRate | 2.600 |
| PASS | - | H01 | - | chair.def.steerGain | 8.000 |
| PASS | - | H01 | - | chair.def.lateralGrip | 6.000 |
| PASS | - | H01 | - | chair.def.rollResistance | 0.250 |
| PASS | - | H01 | - | chair.def.brakeDecel | 6.000 |
| PASS | - | H01 | - | chair.def.uprightTorque | 18.000 |
| PASS | - | H01 | - | chair.def.ejectAngle | 55.000 |
| PASS | - | H01 | - | chair.def.tipWarnAngle_below_eject | 25.000 |
| PASS | - | H01 | - | chair.def.impactEjectDeltaV | 2.600 |
| PASS | - | H01 | - | chair.def.bodyWidth | 0.700 |
| PASS | - | H01 | - | chair.def.pushTiltLimit | 40.000 |
| PASS | - | H01 | - | chair.def.turnLeanAssist | 0.000 |
| PASS | - | H01 | - | chair.def.singleCasterAssist | 0.000 |
| PASS | - | H01 | - | chair.def.com_below_seat | comHeight 0.55 seatHeight 0.50 |
| PASS | - | H02 | - | chair.model | Assets/OfficeChairChaos/Models/H02.prefab |
| PASS | - | H02 | - | chair.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | H02 | - | chair.mesh.size | 15820 verts, 19695 tris |
| PASS | - | H02 | - | chair.mesh.readable | read/write on |
| PASS | - | H02 | - | chair.mesh.normals_uv | ok |
| PASS | - | H02 | - | chair.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | - | H02 | - | chair.texture.H02_albedo | 2048x2048 max 2048 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | - | H02 | - | chair.scale | uniform positive |
| PASS | - | H02 | - | chair.missing_scripts | 0 |
| PASS | - | H02 | - | chair.def.mass | 98.000 |
| PASS | - | H02 | - | chair.def.supportRadius | 0.350 |
| PASS | - | H02 | - | chair.def.casterCount | 5.000 |
| PASS | - | H02 | - | chair.def.comHeight | 0.620 |
| PASS | - | H02 | - | chair.def.seatHeight | 0.520 |
| PASS | - | H02 | - | chair.def.visualHeight | 1.400 |
| PASS | - | H02 | - | chair.def.pushImpulse | 76.000 |
| PASS | - | H02 | - | chair.def.pushInterval | 0.420 |
| PASS | - | H02 | - | chair.def.softSpeed | 6.800 |
| PASS | - | H02 | - | chair.def.maxYawRate | 2.000 |
| PASS | - | H02 | - | chair.def.steerGain | 6.500 |
| PASS | - | H02 | - | chair.def.lateralGrip | 4.500 |
| PASS | - | H02 | - | chair.def.rollResistance | 0.180 |
| PASS | - | H02 | - | chair.def.brakeDecel | 6.000 |
| PASS | - | H02 | - | chair.def.uprightTorque | 16.000 |
| PASS | - | H02 | - | chair.def.ejectAngle | 55.000 |
| PASS | - | H02 | - | chair.def.tipWarnAngle_below_eject | 25.000 |
| PASS | - | H02 | - | chair.def.impactEjectDeltaV | 2.600 |
| PASS | - | H02 | - | chair.def.bodyWidth | 0.750 |
| PASS | - | H02 | - | chair.def.pushTiltLimit | 40.000 |
| PASS | - | H02 | - | chair.def.turnLeanAssist | 0.000 |
| PASS | - | H02 | - | chair.def.singleCasterAssist | 0.000 |
| PASS | - | H02 | - | chair.def.com_below_seat | comHeight 0.62 seatHeight 0.52 |
| PASS | - | H03 | - | chair.model | Assets/OfficeChairChaos/Models/H03.prefab |
| PASS | - | H03 | - | chair.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | H03 | - | chair.mesh.size | 15830 verts, 18993 tris |
| PASS | - | H03 | - | chair.mesh.readable | read/write on |
| PASS | - | H03 | - | chair.mesh.normals_uv | ok |
| PASS | - | H03 | - | chair.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | - | H03 | - | chair.texture.H03_albedo | 2048x2048 max 2048 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | - | H03 | - | chair.scale | uniform positive |
| PASS | - | H03 | - | chair.missing_scripts | 0 |
| PASS | - | H03 | - | chair.def.mass | 140.000 |
| PASS | - | H03 | - | chair.def.supportRadius | 0.500 |
| PASS | - | H03 | - | chair.def.casterCount | 6.000 |
| PASS | - | H03 | - | chair.def.comHeight | 0.500 |
| PASS | - | H03 | - | chair.def.seatHeight | 0.500 |
| PASS | - | H03 | - | chair.def.visualHeight | 1.200 |
| PASS | - | H03 | - | chair.def.pushImpulse | 118.000 |
| PASS | - | H03 | - | chair.def.pushInterval | 0.460 |
| PASS | - | H03 | - | chair.def.softSpeed | 6.000 |
| PASS | - | H03 | - | chair.def.maxYawRate | 1.900 |
| PASS | - | H03 | - | chair.def.steerGain | 6.000 |
| PASS | - | H03 | - | chair.def.lateralGrip | 7.000 |
| PASS | - | H03 | - | chair.def.rollResistance | 0.220 |
| PASS | - | H03 | - | chair.def.brakeDecel | 6.000 |
| PASS | - | H03 | - | chair.def.uprightTorque | 30.000 |
| PASS | - | H03 | - | chair.def.ejectAngle | 58.000 |
| PASS | - | H03 | - | chair.def.tipWarnAngle_below_eject | 28.000 |
| PASS | - | H03 | - | chair.def.impactEjectDeltaV | 3.400 |
| PASS | - | H03 | - | chair.def.bodyWidth | 1.000 |
| PASS | - | H03 | - | chair.def.pushTiltLimit | 40.000 |
| PASS | - | H03 | - | chair.def.turnLeanAssist | 0.000 |
| PASS | - | H03 | - | chair.def.singleCasterAssist | 0.000 |
| PASS | - | H03 | - | chair.def.com_below_seat | comHeight 0.50 seatHeight 0.50 |
| PASS | - | H04 | - | chair.model | Assets/OfficeChairChaos/Models/H04.prefab |
| PASS | - | H04 | - | chair.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | H04 | - | chair.mesh.size | 15430 verts, 20720 tris |
| PASS | - | H04 | - | chair.mesh.readable | read/write on |
| PASS | - | H04 | - | chair.mesh.normals_uv | ok |
| PASS | - | H04 | - | chair.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | - | H04 | - | chair.texture.H04_albedo | 2048x2048 max 2048 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | - | H04 | - | chair.scale | uniform positive |
| PASS | - | H04 | - | chair.missing_scripts | 0 |
| PASS | - | H04 | - | chair.def.mass | 80.000 |
| PASS | - | H04 | - | chair.def.supportRadius | 0.350 |
| PASS | - | H04 | - | chair.def.casterCount | 4.000 |
| PASS | - | H04 | - | chair.def.comHeight | 0.620 |
| PASS | - | H04 | - | chair.def.seatHeight | 0.780 |
| PASS | - | H04 | - | chair.def.visualHeight | 1.000 |
| PASS | - | H04 | - | chair.def.pushImpulse | 64.000 |
| PASS | - | H04 | - | chair.def.pushInterval | 0.380 |
| PASS | - | H04 | - | chair.def.softSpeed | 6.300 |
| PASS | - | H04 | - | chair.def.maxYawRate | 3.400 |
| PASS | - | H04 | - | chair.def.steerGain | 10.000 |
| PASS | - | H04 | - | chair.def.lateralGrip | 6.000 |
| PASS | - | H04 | - | chair.def.rollResistance | 0.220 |
| PASS | - | H04 | - | chair.def.brakeDecel | 6.000 |
| PASS | - | H04 | - | chair.def.uprightTorque | 22.000 |
| PASS | - | H04 | - | chair.def.ejectAngle | 52.000 |
| PASS | - | H04 | - | chair.def.tipWarnAngle_below_eject | 26.000 |
| PASS | - | H04 | - | chair.def.impactEjectDeltaV | 2.200 |
| PASS | - | H04 | - | chair.def.bodyWidth | 0.550 |
| PASS | - | H04 | - | chair.def.pushTiltLimit | 28.000 |
| PASS | - | H04 | - | chair.def.turnLeanAssist | 0.060 |
| PASS | - | H04 | - | chair.def.singleCasterAssist | 0.600 |
| PASS | - | H04 | - | chair.def.com_below_seat | comHeight 0.62 seatHeight 0.78 |
| PASS | C01 | - | - | character.model | Assets/OfficeChairChaos/Models/C01.prefab |
| PASS | C01 | - | - | character.mesh.refs | 1 mesh(es), 0 missing |
| INFO | C01 | - | - | character.mesh.size | 27090 verts, 35756 tris |
| PASS | C01 | - | - | character.mesh.readable | read/write on |
| PASS | C01 | - | - | character.mesh.normals_uv | ok |
| PASS | C01 | - | - | character.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | C01 | - | - | character.texture.C01_albedo | 2048x2048 max 2048 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | C01 | - | - | character.scale | uniform positive |
| PASS | C01 | - | - | character.missing_scripts | 0 |
| PASS | C01 | - | - | character.def.seatedHeight | 1.300 |
| PASS | C01 | - | - | character.def.modelYaw | 90.000 |
| PASS | C01 | - | - | character.stick | stick_broom (default) |
| PASS | C02 | - | - | character.model | Assets/OfficeChairChaos/Models/C02.prefab |
| PASS | C02 | - | - | character.mesh.refs | 1 mesh(es), 0 missing |
| INFO | C02 | - | - | character.mesh.size | 25743 verts, 35751 tris |
| PASS | C02 | - | - | character.mesh.readable | read/write on |
| PASS | C02 | - | - | character.mesh.normals_uv | ok |
| PASS | C02 | - | - | character.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | C02 | - | - | character.texture.C02_albedo | 2048x2048 max 2048 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | C02 | - | - | character.scale | uniform positive |
| PASS | C02 | - | - | character.missing_scripts | 0 |
| PASS | C02 | - | - | character.def.seatedHeight | 1.340 |
| PASS | C02 | - | - | character.def.modelYaw | 90.000 |
| PASS | C02 | - | - | character.stick | stick_grabber (default) |
| PASS | C03 | - | - | character.model | Assets/OfficeChairChaos/Models/C03.prefab |
| PASS | C03 | - | - | character.mesh.refs | 1 mesh(es), 0 missing |
| INFO | C03 | - | - | character.mesh.size | 26437 verts, 38242 tris |
| PASS | C03 | - | - | character.mesh.readable | read/write on |
| PASS | C03 | - | - | character.mesh.normals_uv | ok |
| PASS | C03 | - | - | character.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | C03 | - | - | character.texture.C03_albedo | 2048x2048 max 2048 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | C03 | - | - | character.scale | uniform positive |
| PASS | C03 | - | - | character.missing_scripts | 0 |
| PASS | C03 | - | - | character.def.seatedHeight | 1.240 |
| PASS | C03 | - | - | character.def.modelYaw | 90.000 |
| PASS | C03 | - | - | character.stick | stick_broom (default) |
| PASS | C04 | - | - | character.model | Assets/OfficeChairChaos/Models/C04.prefab |
| PASS | C04 | - | - | character.mesh.refs | 1 mesh(es), 0 missing |
| INFO | C04 | - | - | character.mesh.size | 27932 verts, 36588 tris |
| PASS | C04 | - | - | character.mesh.readable | read/write on |
| PASS | C04 | - | - | character.mesh.normals_uv | ok |
| PASS | C04 | - | - | character.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | C04 | - | - | character.texture.C04_albedo | 2048x2048 max 2048 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | C04 | - | - | character.scale | uniform positive |
| PASS | C04 | - | - | character.missing_scripts | 0 |
| PASS | C04 | - | - | character.def.seatedHeight | 1.180 |
| PASS | C04 | - | - | character.def.modelYaw | 0.000 |
| PASS | C04 | - | - | character.stick | stick_pointer (default) |
| PASS | C05 | - | - | character.model | Assets/OfficeChairChaos/Models/C05.prefab |
| PASS | C05 | - | - | character.mesh.refs | 1 mesh(es), 0 missing |
| INFO | C05 | - | - | character.mesh.size | 35769 verts, 36066 tris |
| PASS | C05 | - | - | character.mesh.readable | read/write on |
| PASS | C05 | - | - | character.mesh.normals_uv | ok |
| PASS | C05 | - | - | character.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | C05 | - | - | character.texture.C05_albedo | 2048x2048 max 2048 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | C05 | - | - | character.scale | uniform positive |
| PASS | C05 | - | - | character.missing_scripts | 0 |
| PASS | C05 | - | - | character.def.seatedHeight | 1.360 |
| PASS | C05 | - | - | character.def.modelYaw | 90.000 |
| PASS | C05 | - | - | character.stick | lance (default) |
| PASS | C06 | - | - | character.model | Assets/OfficeChairChaos/Models/C06.prefab |
| PASS | C06 | - | - | character.mesh.refs | 1 mesh(es), 0 missing |
| INFO | C06 | - | - | character.mesh.size | 31948 verts, 39986 tris |
| PASS | C06 | - | - | character.mesh.readable | read/write on |
| PASS | C06 | - | - | character.mesh.normals_uv | ok |
| PASS | C06 | - | - | character.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | C06 | - | - | character.texture.C06_albedo | 2048x2048 max 2048 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | C06 | - | - | character.scale | uniform positive |
| PASS | C06 | - | - | character.missing_scripts | 0 |
| PASS | C06 | - | - | character.def.seatedHeight | 1.340 |
| PASS | C06 | - | - | character.def.modelYaw | 90.000 |
| PASS | C06 | - | - | character.stick | stick_broom (default) |
| PASS | C07 | - | - | character.model | Assets/OfficeChairChaos/Models/C07.prefab |
| PASS | C07 | - | - | character.mesh.refs | 1 mesh(es), 0 missing |
| INFO | C07 | - | - | character.mesh.size | 40331 verts, 34470 tris |
| PASS | C07 | - | - | character.mesh.readable | read/write on |
| PASS | C07 | - | - | character.mesh.normals_uv | ok |
| PASS | C07 | - | - | character.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | C07 | - | - | character.texture.C07_albedo | 2048x2048 max 2048 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | C07 | - | - | character.scale | uniform positive |
| PASS | C07 | - | - | character.missing_scripts | 0 |
| PASS | C07 | - | - | character.def.seatedHeight | 1.260 |
| PASS | C07 | - | - | character.def.modelYaw | 90.000 |
| PASS | C07 | - | - | character.stick | stick_broom (default) |
| INFO | - | - | W03 | wheel.model | none: uses the chair's moulded casters |
| PASS | - | - | W03 | wheel.def.modelSize | 1.600 |
| PASS | - | - | W03 | wheel.def.wheelScale | 1.000 |
| PASS | - | - | W03 | wheel.def.particleSize | 0.120 |
| INFO | - | - | W03 | wheel.def.flags | shape Ball spins True trail False floaty False yaw 0 pitch 0 |
| PASS | - | - | W01 | wheel.model | Assets/OfficeChairChaos/Models/W01.prefab |
| PASS | - | - | W01 | wheel.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | W01 | wheel.mesh.size | 3133 verts, 3200 tris |
| PASS | - | - | W01 | wheel.mesh.readable | read/write on |
| PASS | - | - | W01 | wheel.mesh.normals_uv | ok |
| PASS | - | - | W01 | wheel.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | - | - | W01 | wheel.texture.W01_albedo | 512x512 max 512 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | - | - | W01 | wheel.scale | uniform positive |
| PASS | - | - | W01 | wheel.missing_scripts | 0 |
| PASS | - | - | W01 | wheel.def.modelSize | 1.300 |
| PASS | - | - | W01 | wheel.def.wheelScale | 1.000 |
| PASS | - | - | W01 | wheel.def.particleSize | 0.120 |
| INFO | - | - | W01 | wheel.def.flags | shape Disc spins True trail True floaty False yaw 0 pitch 0 |
| PASS | - | - | W06 | wheel.model | Assets/OfficeChairChaos/Models/W06.prefab |
| PASS | - | - | W06 | wheel.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | W06 | wheel.mesh.size | 2647 verts, 2814 tris |
| PASS | - | - | W06 | wheel.mesh.readable | read/write on |
| PASS | - | - | W06 | wheel.mesh.normals_uv | ok |
| PASS | - | - | W06 | wheel.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | - | - | W06 | wheel.texture.W06_albedo | 512x512 max 512 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | - | - | W06 | wheel.scale | uniform positive |
| PASS | - | - | W06 | wheel.missing_scripts | 0 |
| PASS | - | - | W06 | wheel.def.modelSize | 1.250 |
| PASS | - | - | W06 | wheel.def.wheelScale | 1.000 |
| PASS | - | - | W06 | wheel.def.particleSize | 0.120 |
| INFO | - | - | W06 | wheel.def.flags | shape Shell spins False trail True floaty False yaw 180 pitch 0 |
| PASS | - | - | W02 | wheel.model | Assets/OfficeChairChaos/Models/W02.prefab |
| PASS | - | - | W02 | wheel.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | W02 | wheel.mesh.size | 2840 verts, 2944 tris |
| PASS | - | - | W02 | wheel.mesh.readable | read/write on |
| PASS | - | - | W02 | wheel.mesh.normals_uv | ok |
| PASS | - | - | W02 | wheel.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | - | - | W02 | wheel.texture.W02_albedo | 512x512 max 512 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | - | - | W02 | wheel.scale | uniform positive |
| PASS | - | - | W02 | wheel.missing_scripts | 0 |
| PASS | - | - | W02 | wheel.def.modelSize | 1.500 |
| PASS | - | - | W02 | wheel.def.wheelScale | 1.000 |
| PASS | - | - | W02 | wheel.def.particleSize | 0.120 |
| INFO | - | - | W02 | wheel.def.flags | shape Ship spins True trail False floaty False yaw 0 pitch 0 |
| PASS | - | - | W04 | wheel.model | Assets/OfficeChairChaos/Models/W04.prefab |
| PASS | - | - | W04 | wheel.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | W04 | wheel.mesh.size | 3801 verts, 3430 tris |
| PASS | - | - | W04 | wheel.mesh.readable | read/write on |
| PASS | - | - | W04 | wheel.mesh.normals_uv | ok |
| PASS | - | - | W04 | wheel.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | - | - | W04 | wheel.texture.W04_albedo | 512x512 max 512 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | - | - | W04 | wheel.scale | uniform positive |
| PASS | - | - | W04 | wheel.missing_scripts | 0 |
| PASS | - | - | W04 | wheel.def.modelSize | 0.800 |
| PASS | - | - | W04 | wheel.def.wheelScale | 1.000 |
| PASS | - | - | W04 | wheel.def.particleSize | 0.120 |
| INFO | - | - | W04 | wheel.def.flags | shape Board spins False trail False floaty False yaw 270 pitch 0 |
| PASS | - | - | W05 | wheel.model | Assets/OfficeChairChaos/Models/W05.prefab |
| PASS | - | - | W05 | wheel.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | W05 | wheel.mesh.size | 2662 verts, 2862 tris |
| PASS | - | - | W05 | wheel.mesh.readable | read/write on |
| PASS | - | - | W05 | wheel.mesh.normals_uv | ok |
| PASS | - | - | W05 | wheel.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | - | - | W05 | wheel.texture.W05_albedo | 512x512 max 512 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | - | - | W05 | wheel.scale | uniform positive |
| PASS | - | - | W05 | wheel.missing_scripts | 0 |
| PASS | - | - | W05 | wheel.def.modelSize | 1.400 |
| PASS | - | - | W05 | wheel.def.wheelScale | 1.000 |
| PASS | - | - | W05 | wheel.def.particleSize | 0.120 |
| INFO | - | - | W05 | wheel.def.flags | shape Ball spins True trail False floaty False yaw 0 pitch 0 |
| PASS | - | - | W07 | wheel.model | Assets/OfficeChairChaos/Models/W07.prefab |
| PASS | - | - | W07 | wheel.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | W07 | wheel.mesh.size | 4319 verts, 3906 tris |
| PASS | - | - | W07 | wheel.mesh.readable | read/write on |
| PASS | - | - | W07 | wheel.mesh.normals_uv | ok |
| PASS | - | - | W07 | wheel.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | - | - | W07 | wheel.texture.W07_albedo | 512x512 max 512 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | - | - | W07 | wheel.scale | uniform positive |
| PASS | - | - | W07 | wheel.missing_scripts | 0 |
| PASS | - | - | W07 | wheel.def.modelSize | 1.300 |
| PASS | - | - | W07 | wheel.def.wheelScale | 1.000 |
| PASS | - | - | W07 | wheel.def.particleSize | 0.120 |
| INFO | - | - | W07 | wheel.def.flags | shape Ball spins False trail False floaty True yaw 0 pitch 0 |
| PASS | - | - | - | stick.stick_pointer.model | Assets/OfficeChairChaos/Models/stick_pointer.prefab |
| PASS | - | - | - | stick.stick_pointer.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | stick.stick_pointer.mesh.size | 3444 verts, 4990 tris |
| PASS | - | - | - | stick.stick_pointer.mesh.readable | read/write on |
| PASS | - | - | - | stick.stick_pointer.mesh.normals_uv | ok |
| PASS | - | - | - | stick.stick_pointer.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | - | - | - | stick.stick_pointer.texture.stick_pointer_albedo | 512x512 max 512 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | - | - | - | stick.stick_pointer.scale | uniform positive |
| PASS | - | - | - | stick.stick_pointer.missing_scripts | 0 |
| PASS | - | - | - | stick.stick_pointer.axis | min.y 0.000 size (0.201, 1.287, 0.173) |
| PASS | - | - | - | stick.stick_grabber.model | Assets/OfficeChairChaos/Models/stick_grabber.prefab |
| PASS | - | - | - | stick.stick_grabber.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | stick.stick_grabber.mesh.size | 3762 verts, 4606 tris |
| PASS | - | - | - | stick.stick_grabber.mesh.readable | read/write on |
| PASS | - | - | - | stick.stick_grabber.mesh.normals_uv | ok |
| PASS | - | - | - | stick.stick_grabber.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | - | - | - | stick.stick_grabber.texture.stick_grabber_albedo | 512x512 max 512 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | - | - | - | stick.stick_grabber.scale | uniform positive |
| PASS | - | - | - | stick.stick_grabber.missing_scripts | 0 |
| PASS | - | - | - | stick.stick_grabber.axis | min.y 0.000 size (0.221, 1.214, 0.400) |
| PASS | - | - | - | stick.stick_broom.model | Assets/OfficeChairChaos/Models/stick_broom.prefab |
| PASS | - | - | - | stick.stick_broom.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | stick.stick_broom.mesh.size | 3269 verts, 4988 tris |
| PASS | - | - | - | stick.stick_broom.mesh.readable | read/write on |
| PASS | - | - | - | stick.stick_broom.mesh.normals_uv | ok |
| PASS | - | - | - | stick.stick_broom.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | - | - | - | stick.stick_broom.texture.stick_broom_albedo | 512x512 max 512 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | - | - | - | stick.stick_broom.scale | uniform positive |
| PASS | - | - | - | stick.stick_broom.missing_scripts | 0 |
| PASS | - | - | - | stick.stick_broom.axis | min.y 0.000 size (0.234, 1.288, 0.123) |
| PASS | - | - | - | stick.lance.model | Assets/OfficeChairChaos/Models/lance.prefab |
| PASS | - | - | - | stick.lance.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | stick.lance.mesh.size | 3413 verts, 4606 tris |
| PASS | - | - | - | stick.lance.mesh.readable | read/write on |
| PASS | - | - | - | stick.lance.mesh.normals_uv | ok |
| PASS | - | - | - | stick.lance.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | - | - | - | stick.lance.texture.lance_albedo | 512x512 max 512 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | - | - | - | stick.lance.scale | uniform positive |
| PASS | - | - | - | stick.lance.missing_scripts | 0 |
| PASS | - | - | - | stick.lance.axis | size (0.196, 0.184, 0.980) |
| PASS | - | - | - | prop.desk.model | Assets/OfficeChairChaos/Models/desk.prefab |
| PASS | - | - | - | prop.desk.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | prop.desk.mesh.size | 3738 verts, 3712 tris |
| PASS | - | - | - | prop.desk.mesh.readable | read/write on |
| PASS | - | - | - | prop.desk.mesh.normals_uv | ok |
| PASS | - | - | - | prop.desk.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | - | - | - | prop.desk.texture.desk_albedo | 512x512 max 512 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | - | - | - | prop.desk.scale | uniform positive |
| PASS | - | - | - | prop.desk.missing_scripts | 0 |
| PASS | - | - | - | prop.watercooler.model | Assets/OfficeChairChaos/Models/watercooler.prefab |
| PASS | - | - | - | prop.watercooler.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | prop.watercooler.mesh.size | 3550 verts, 3176 tris |
| PASS | - | - | - | prop.watercooler.mesh.readable | read/write on |
| PASS | - | - | - | prop.watercooler.mesh.normals_uv | ok |
| PASS | - | - | - | prop.watercooler.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | - | - | - | prop.watercooler.texture.watercooler_albedo | 512x512 max 512 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | - | - | - | prop.watercooler.scale | uniform positive |
| PASS | - | - | - | prop.watercooler.missing_scripts | 0 |
| PASS | - | - | - | prop.plant.model | Assets/OfficeChairChaos/Models/plant.prefab |
| PASS | - | - | - | prop.plant.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | prop.plant.mesh.size | 5282 verts, 4448 tris |
| PASS | - | - | - | prop.plant.mesh.readable | read/write on |
| PASS | - | - | - | prop.plant.mesh.normals_uv | ok |
| PASS | - | - | - | prop.plant.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | - | - | - | prop.plant.texture.plant_albedo | 512x512 max 512 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | - | - | - | prop.plant.scale | uniform positive |
| PASS | - | - | - | prop.plant.missing_scripts | 0 |
| PASS | - | - | - | prop.vending.model | Assets/OfficeChairChaos/Models/vending.prefab |
| PASS | - | - | - | prop.vending.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | prop.vending.mesh.size | 4818 verts, 4736 tris |
| PASS | - | - | - | prop.vending.mesh.readable | read/write on |
| PASS | - | - | - | prop.vending.mesh.normals_uv | ok |
| PASS | - | - | - | prop.vending.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | - | - | - | prop.vending.texture.vending_albedo | 512x512 max 512 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | - | - | - | prop.vending.scale | uniform positive |
| PASS | - | - | - | prop.vending.missing_scripts | 0 |
| PASS | - | - | - | prop.copier.model | Assets/OfficeChairChaos/Models/copier.prefab |
| PASS | - | - | - | prop.copier.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | prop.copier.mesh.size | 3221 verts, 3328 tris |
| PASS | - | - | - | prop.copier.mesh.readable | read/write on |
| PASS | - | - | - | prop.copier.mesh.normals_uv | ok |
| PASS | - | - | - | prop.copier.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | - | - | - | prop.copier.texture.copier_albedo | 512x512 max 512 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | - | - | - | prop.copier.scale | uniform positive |
| PASS | - | - | - | prop.copier.missing_scripts | 0 |
| PASS | - | - | - | prop.fridge.model | Assets/OfficeChairChaos/Models/fridge.prefab |
| PASS | - | - | - | prop.fridge.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | prop.fridge.mesh.size | 5533 verts, 4632 tris |
| PASS | - | - | - | prop.fridge.mesh.readable | read/write on |
| PASS | - | - | - | prop.fridge.mesh.normals_uv | ok |
| PASS | - | - | - | prop.fridge.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | - | - | - | prop.fridge.texture.fridge_albedo | 512x512 max 512 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | - | - | - | prop.fridge.scale | uniform positive |
| PASS | - | - | - | prop.fridge.missing_scripts | 0 |
| PASS | - | - | - | prop.cone.model | Assets/OfficeChairChaos/Models/cone.prefab |
| PASS | - | - | - | prop.cone.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | prop.cone.mesh.size | 4132 verts, 4924 tris |
| PASS | - | - | - | prop.cone.mesh.readable | read/write on |
| PASS | - | - | - | prop.cone.mesh.normals_uv | ok |
| PASS | - | - | - | prop.cone.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | - | - | - | prop.cone.texture.cone_albedo | 512x512 max 512 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | - | - | - | prop.cone.scale | uniform positive |
| PASS | - | - | - | prop.cone.missing_scripts | 0 |
| PASS | - | - | - | prop.wetfloor.model | Assets/OfficeChairChaos/Models/wetfloor.prefab |
| PASS | - | - | - | prop.wetfloor.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | prop.wetfloor.mesh.size | 2773 verts, 2880 tris |
| PASS | - | - | - | prop.wetfloor.mesh.readable | read/write on |
| PASS | - | - | - | prop.wetfloor.mesh.normals_uv | ok |
| PASS | - | - | - | prop.wetfloor.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | - | - | - | prop.wetfloor.texture.wetfloor_albedo | 512x512 max 512 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | - | - | - | prop.wetfloor.scale | uniform positive |
| PASS | - | - | - | prop.wetfloor.missing_scripts | 0 |
| PASS | - | - | - | prop.filing.model | Assets/OfficeChairChaos/Models/filing.prefab |
| PASS | - | - | - | prop.filing.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | prop.filing.mesh.size | 3913 verts, 3904 tris |
| PASS | - | - | - | prop.filing.mesh.readable | read/write on |
| PASS | - | - | - | prop.filing.mesh.normals_uv | ok |
| PASS | - | - | - | prop.filing.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | - | - | - | prop.filing.texture.filing_albedo | 512x512 max 512 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | - | - | - | prop.filing.scale | uniform positive |
| PASS | - | - | - | prop.filing.missing_scripts | 0 |
| PASS | - | - | - | prop.whiteboard.model | Assets/OfficeChairChaos/Models/whiteboard.prefab |
| PASS | - | - | - | prop.whiteboard.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | prop.whiteboard.mesh.size | 3562 verts, 3455 tris |
| PASS | - | - | - | prop.whiteboard.mesh.readable | read/write on |
| PASS | - | - | - | prop.whiteboard.mesh.normals_uv | ok |
| PASS | - | - | - | prop.whiteboard.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | - | - | - | prop.whiteboard.texture.whiteboard_albedo | 512x512 max 512 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | - | - | - | prop.whiteboard.scale | uniform positive |
| PASS | - | - | - | prop.whiteboard.missing_scripts | 0 |
| PASS | - | - | - | prop.coffee.model | Assets/OfficeChairChaos/Models/coffee.prefab |
| PASS | - | - | - | prop.coffee.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | prop.coffee.mesh.size | 4425 verts, 4480 tris |
| PASS | - | - | - | prop.coffee.mesh.readable | read/write on |
| PASS | - | - | - | prop.coffee.mesh.normals_uv | ok |
| PASS | - | - | - | prop.coffee.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | - | - | - | prop.coffee.texture.coffee_albedo | 512x512 max 512 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | - | - | - | prop.coffee.scale | uniform positive |
| PASS | - | - | - | prop.coffee.missing_scripts | 0 |
| PASS | - | - | - | prop.couch.model | Assets/OfficeChairChaos/Models/couch.prefab |
| PASS | - | - | - | prop.couch.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | prop.couch.mesh.size | 3864 verts, 3904 tris |
| PASS | - | - | - | prop.couch.mesh.readable | read/write on |
| PASS | - | - | - | prop.couch.mesh.normals_uv | ok |
| PASS | - | - | - | prop.couch.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | - | - | - | prop.couch.texture.couch_albedo | 512x512 max 512 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | - | - | - | prop.couch.scale | uniform positive |
| PASS | - | - | - | prop.couch.missing_scripts | 0 |
| PASS | - | - | - | prop.d_trash_small.model | Assets/OfficeChairChaos/Models/Decor/d_trash_small.glb |
| PASS | - | - | - | prop.d_trash_small.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | prop.d_trash_small.mesh.size | 312 verts, 260 tris |
| PASS | - | - | - | prop.d_trash_small.mesh.readable | read/write on |
| WARN | - | - | - | prop.d_trash_small.mesh.normals_uv | no uv0: Trashcan_Small1 |
| PASS | - | - | - | prop.d_trash_small.materials | 2 slot(s), 0 missing; shaders Shader Graphs/glTF-pbrMetallicRoughness |
| PASS | - | - | - | prop.d_trash_small.scale | uniform positive |
| PASS | - | - | - | prop.d_trash_small.missing_scripts | 0 |
| PASS | - | - | - | prop.d_trash_large.model | Assets/OfficeChairChaos/Models/Decor/d_trash_large.glb |
| PASS | - | - | - | prop.d_trash_large.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | prop.d_trash_large.mesh.size | 648 verts, 646 tris |
| PASS | - | - | - | prop.d_trash_large.mesh.readable | read/write on |
| WARN | - | - | - | prop.d_trash_large.mesh.normals_uv | no uv0: Trashcan_Large |
| PASS | - | - | - | prop.d_trash_large.materials | 1 slot(s), 0 missing; shaders Shader Graphs/glTF-pbrMetallicRoughness |
| PASS | - | - | - | prop.d_trash_large.scale | uniform positive |
| PASS | - | - | - | prop.d_trash_large.missing_scripts | 0 |
| PASS | - | - | - | prop.d_box_open.model | Assets/OfficeChairChaos/Models/Decor/d_box_open.glb |
| PASS | - | - | - | prop.d_box_open.mesh.refs | 2 mesh(es), 0 missing |
| INFO | - | - | - | prop.d_box_open.mesh.size | 192 verts, 120 tris |
| PASS | - | - | - | prop.d_box_open.mesh.readable | read/write on |
| PASS | - | - | - | prop.d_box_open.mesh.normals_uv | ok |
| PASS | - | - | - | prop.d_box_open.materials | 4 slot(s), 0 missing; shaders Shader Graphs/glTF-pbrMetallicRoughness |
| PASS | - | - | - | prop.d_box_open.scale | uniform positive |
| PASS | - | - | - | prop.d_box_open.missing_scripts | 0 |
| PASS | - | - | - | prop.d_boxes.model | Assets/OfficeChairChaos/Models/Decor/d_boxes.glb |
| PASS | - | - | - | prop.d_boxes.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | prop.d_boxes.mesh.size | 828 verts, 432 tris |
| PASS | - | - | - | prop.d_boxes.mesh.readable | read/write on |
| WARN | - | - | - | prop.d_boxes.mesh.normals_uv | no uv0: CardboardBoxes_4 |
| PASS | - | - | - | prop.d_boxes.materials | 2 slot(s), 0 missing; shaders Shader Graphs/glTF-pbrMetallicRoughness |
| PASS | - | - | - | prop.d_boxes.scale | uniform positive |
| PASS | - | - | - | prop.d_boxes.missing_scripts | 0 |
| PASS | - | - | - | prop.d_box_closed.model | Assets/OfficeChairChaos/Models/Decor/d_box_closed.glb |
| PASS | - | - | - | prop.d_box_closed.mesh.refs | 2 mesh(es), 0 missing |
| INFO | - | - | - | prop.d_box_closed.mesh.size | 192 verts, 120 tris |
| PASS | - | - | - | prop.d_box_closed.mesh.readable | read/write on |
| PASS | - | - | - | prop.d_box_closed.mesh.normals_uv | ok |
| PASS | - | - | - | prop.d_box_closed.materials | 4 slot(s), 0 missing; shaders Shader Graphs/glTF-pbrMetallicRoughness |
| PASS | - | - | - | prop.d_box_closed.scale | uniform positive |
| PASS | - | - | - | prop.d_box_closed.missing_scripts | 0 |
| PASS | - | - | - | prop.d_bookcase.model | Assets/OfficeChairChaos/Models/Decor/d_bookcase.glb |
| PASS | - | - | - | prop.d_bookcase.mesh.refs | 3 mesh(es), 0 missing |
| INFO | - | - | - | prop.d_bookcase.mesh.size | 21193 verts, 10948 tris |
| PASS | - | - | - | prop.d_bookcase.mesh.readable | read/write on |
| WARN | - | - | - | prop.d_bookcase.mesh.normals_uv | no uv0: BookCase_Single BookCase_RightDoor BookCase_LeftDoor |
| PASS | - | - | - | prop.d_bookcase.materials | 14 slot(s), 0 missing; shaders Shader Graphs/glTF-pbrMetallicRoughness |
| PASS | - | - | - | prop.d_bookcase.scale | uniform positive |
| PASS | - | - | - | prop.d_bookcase.missing_scripts | 0 |
| PASS | - | - | - | prop.d_lamp.model | Assets/OfficeChairChaos/Models/Decor/d_lamp.glb |
| PASS | - | - | - | prop.d_lamp.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | prop.d_lamp.mesh.size | 288 verts, 356 tris |
| PASS | - | - | - | prop.d_lamp.mesh.readable | read/write on |
| WARN | - | - | - | prop.d_lamp.mesh.normals_uv | no uv0: Light_Desk |
| PASS | - | - | - | prop.d_lamp.materials | 3 slot(s), 0 missing; shaders Shader Graphs/glTF-pbrMetallicRoughness |
| PASS | - | - | - | prop.d_lamp.scale | uniform positive |
| PASS | - | - | - | prop.d_lamp.missing_scripts | 0 |
| PASS | - | - | - | prop.d_laptop.model | Assets/OfficeChairChaos/Models/Decor/d_laptop.glb |
| PASS | - | - | - | prop.d_laptop.mesh.refs | 2 mesh(es), 0 missing |
| INFO | - | - | - | prop.d_laptop.mesh.size | 184 verts, 136 tris |
| PASS | - | - | - | prop.d_laptop.mesh.readable | read/write on |
| PASS | - | - | - | prop.d_laptop.mesh.normals_uv | ok |
| PASS | - | - | - | prop.d_laptop.materials | 6 slot(s), 0 missing; shaders Shader Graphs/glTF-pbrMetallicRoughness |
| PASS | - | - | - | prop.d_laptop.scale | uniform positive |
| PASS | - | - | - | prop.d_laptop.missing_scripts | 0 |
| PASS | - | - | - | prop.d_screen.model | Assets/OfficeChairChaos/Models/Decor/d_screen.glb |
| PASS | - | - | - | prop.d_screen.mesh.refs | 2 mesh(es), 0 missing |
| INFO | - | - | - | prop.d_screen.mesh.size | 228 verts, 144 tris |
| PASS | - | - | - | prop.d_screen.mesh.readable | read/write on |
| PASS | - | - | - | prop.d_screen.mesh.normals_uv | ok |
| PASS | - | - | - | prop.d_screen.materials | 4 slot(s), 0 missing; shaders Shader Graphs/glTF-pbrMetallicRoughness |
| PASS | - | - | - | prop.d_screen.scale | uniform positive |
| PASS | - | - | - | prop.d_screen.missing_scripts | 0 |
| PASS | - | - | - | prop.d_monitor.model | Assets/OfficeChairChaos/Models/Decor/d_monitor.glb |
| PASS | - | - | - | prop.d_monitor.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | prop.d_monitor.mesh.size | 186 verts, 84 tris |
| PASS | - | - | - | prop.d_monitor.mesh.readable | read/write on |
| PASS | - | - | - | prop.d_monitor.mesh.normals_uv | ok |
| PASS | - | - | - | prop.d_monitor.materials | 1 slot(s), 0 missing; shaders Shader Graphs/glTF-pbrMetallicRoughness |
| INFO | - | - | - | prop.d_monitor.texture.House_Props_Diffuse.png | 128x128 (not an imported texture) |
| PASS | - | - | - | prop.d_monitor.scale | uniform positive |
| PASS | - | - | - | prop.d_monitor.missing_scripts | 0 |
| PASS | - | - | - | prop.d_bottle.model | Assets/OfficeChairChaos/Models/Decor/d_bottle.glb |
| PASS | - | - | - | prop.d_bottle.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | prop.d_bottle.mesh.size | 552 verts, 288 tris |
| PASS | - | - | - | prop.d_bottle.mesh.readable | read/write on |
| WARN | - | - | - | prop.d_bottle.mesh.normals_uv | no uv0: WaterBottle_3 |
| PASS | - | - | - | prop.d_bottle.materials | 3 slot(s), 0 missing; shaders Shader Graphs/glTF-pbrMetallicRoughness |
| PASS | - | - | - | prop.d_bottle.scale | uniform positive |
| PASS | - | - | - | prop.d_bottle.missing_scripts | 0 |
| PASS | - | - | - | prop.d_papers.model | Assets/OfficeChairChaos/Models/Decor/d_papers.glb |
| PASS | - | - | - | prop.d_papers.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | prop.d_papers.mesh.size | 32 verts, 16 tris |
| PASS | - | - | - | prop.d_papers.mesh.readable | read/write on |
| WARN | - | - | - | prop.d_papers.mesh.normals_uv | no uv0: Debris_Papers_2 |
| PASS | - | - | - | prop.d_papers.materials | 1 slot(s), 0 missing; shaders Shader Graphs/glTF-pbrMetallicRoughness |
| PASS | - | - | - | prop.d_papers.scale | uniform positive |
| PASS | - | - | - | prop.d_papers.missing_scripts | 0 |
| PASS | - | - | - | prop.d_trashbags.model | Assets/OfficeChairChaos/Models/Decor/d_trashbags.glb |
| PASS | - | - | - | prop.d_trashbags.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | prop.d_trashbags.mesh.size | 1833 verts, 2088 tris |
| PASS | - | - | - | prop.d_trashbags.mesh.readable | read/write on |
| PASS | - | - | - | prop.d_trashbags.mesh.normals_uv | ok |
| PASS | - | - | - | prop.d_trashbags.materials | 1 slot(s), 0 missing; shaders Shader Graphs/glTF-pbrMetallicRoughness |
| INFO | - | - | - | prop.d_trashbags.texture.Zombie_Atlas.png | 512x512 (not an imported texture) |
| PASS | - | - | - | prop.d_trashbags.scale | uniform positive |
| PASS | - | - | - | prop.d_trashbags.missing_scripts | 0 |
| PASS | - | - | - | prop.d_coatrack.model | Assets/OfficeChairChaos/Models/Decor/d_coatrack.glb |
| PASS | - | - | - | prop.d_coatrack.mesh.refs | 2 mesh(es), 0 missing |
| INFO | - | - | - | prop.d_coatrack.mesh.size | 600 verts, 380 tris |
| PASS | - | - | - | prop.d_coatrack.mesh.readable | read/write on |
| PASS | - | - | - | prop.d_coatrack.mesh.normals_uv | ok |
| PASS | - | - | - | prop.d_coatrack.materials | 2 slot(s), 0 missing; shaders Shader Graphs/glTF-pbrMetallicRoughness |
| PASS | - | - | - | prop.d_coatrack.scale | uniform positive |
| PASS | - | - | - | prop.d_coatrack.missing_scripts | 0 |
| PASS | - | - | - | prop.d_officechair.model | Assets/OfficeChairChaos/Models/Decor/d_officechair.glb |
| PASS | - | - | - | prop.d_officechair.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | prop.d_officechair.mesh.size | 4135 verts, 2116 tris |
| PASS | - | - | - | prop.d_officechair.mesh.readable | read/write on |
| WARN | - | - | - | prop.d_officechair.mesh.normals_uv | no uv0: OfficeChair |
| PASS | - | - | - | prop.d_officechair.materials | 3 slot(s), 0 missing; shaders Shader Graphs/glTF-pbrMetallicRoughness |
| PASS | - | - | - | prop.d_officechair.scale | uniform positive |
| PASS | - | - | - | prop.d_officechair.missing_scripts | 0 |
| PASS | - | - | - | prop.d_plant_tall.model | Assets/OfficeChairChaos/Models/Decor/d_plant_tall.glb |
| PASS | - | - | - | prop.d_plant_tall.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | prop.d_plant_tall.mesh.size | 423 verts, 449 tris |
| PASS | - | - | - | prop.d_plant_tall.mesh.readable | read/write on |
| WARN | - | - | - | prop.d_plant_tall.mesh.normals_uv | no uv0: Houseplant_7 |
| PASS | - | - | - | prop.d_plant_tall.materials | 3 slot(s), 0 missing; shaders Shader Graphs/glTF-pbrMetallicRoughness |
| PASS | - | - | - | prop.d_plant_tall.scale | uniform positive |
| PASS | - | - | - | prop.d_plant_tall.missing_scripts | 0 |
| PASS | - | - | - | prop.d_plant_small.model | Assets/OfficeChairChaos/Models/Decor/d_plant_small.glb |
| PASS | - | - | - | prop.d_plant_small.mesh.refs | 3 mesh(es), 0 missing |
| INFO | - | - | - | prop.d_plant_small.mesh.size | 192 verts, 104 tris |
| PASS | - | - | - | prop.d_plant_small.mesh.readable | read/write on |
| PASS | - | - | - | prop.d_plant_small.mesh.normals_uv | ok |
| PASS | - | - | - | prop.d_plant_small.materials | 5 slot(s), 0 missing; shaders Shader Graphs/glTF-pbrMetallicRoughness |
| PASS | - | - | - | prop.d_plant_small.scale | uniform positive |
| PASS | - | - | - | prop.d_plant_small.missing_scripts | 0 |
| PASS | - | - | - | prop.d_printer.model | Assets/OfficeChairChaos/Models/Decor/d_printer.glb |
| PASS | - | - | - | prop.d_printer.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | prop.d_printer.mesh.size | 399 verts, 182 tris |
| PASS | - | - | - | prop.d_printer.mesh.readable | read/write on |
| PASS | - | - | - | prop.d_printer.mesh.normals_uv | ok |
| PASS | - | - | - | prop.d_printer.materials | 1 slot(s), 0 missing; shaders Shader Graphs/glTF-pbrMetallicRoughness |
| INFO | - | - | - | prop.d_printer.texture.House_Props_Diffuse.png | 128x128 (not an imported texture) |
| PASS | - | - | - | prop.d_printer.scale | uniform positive |
| PASS | - | - | - | prop.d_printer.missing_scripts | 0 |
| PASS | - | - | - | prop.d_rug.model | Assets/OfficeChairChaos/Models/Decor/d_rug.glb |
| PASS | - | - | - | prop.d_rug.mesh.refs | 2 mesh(es), 0 missing |
| INFO | - | - | - | prop.d_rug.mesh.size | 80 verts, 56 tris |
| PASS | - | - | - | prop.d_rug.mesh.readable | read/write on |
| PASS | - | - | - | prop.d_rug.mesh.normals_uv | ok |
| PASS | - | - | - | prop.d_rug.materials | 4 slot(s), 0 missing; shaders Shader Graphs/glTF-pbrMetallicRoughness |
| PASS | - | - | - | prop.d_rug.scale | uniform positive |
| PASS | - | - | - | prop.d_rug.missing_scripts | 0 |
| PASS | - | - | - | prop.d_painting.model | Assets/OfficeChairChaos/Models/Decor/d_painting.glb |
| PASS | - | - | - | prop.d_painting.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | prop.d_painting.mesh.size | 446 verts, 164 tris |
| PASS | - | - | - | prop.d_painting.mesh.readable | read/write on |
| PASS | - | - | - | prop.d_painting.mesh.normals_uv | ok |
| PASS | - | - | - | prop.d_painting.materials | 1 slot(s), 0 missing; shaders Shader Graphs/glTF-pbrMetallicRoughness |
| INFO | - | - | - | prop.d_painting.texture.House_Props_Diffuse.png | 128x128 (not an imported texture) |
| PASS | - | - | - | prop.d_painting.scale | uniform positive |
| PASS | - | - | - | prop.d_painting.missing_scripts | 0 |
| PASS | - | - | - | prop.d_mug.model | Assets/OfficeChairChaos/Models/Decor/d_mug.glb |
| PASS | - | - | - | prop.d_mug.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | prop.d_mug.mesh.size | 356 verts, 232 tris |
| PASS | - | - | - | prop.d_mug.mesh.readable | read/write on |
| PASS | - | - | - | prop.d_mug.mesh.normals_uv | ok |
| PASS | - | - | - | prop.d_mug.materials | 2 slot(s), 0 missing; shaders Shader Graphs/glTF-pbrMetallicRoughness |
| PASS | - | - | - | prop.d_mug.scale | uniform positive |
| PASS | - | - | - | prop.d_mug.missing_scripts | 0 |
| PASS | - | - | - | prop.d_armchair.model | Assets/OfficeChairChaos/Models/Decor/d_armchair.glb |
| PASS | - | - | - | prop.d_armchair.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | prop.d_armchair.mesh.size | 300 verts, 162 tris |
| PASS | - | - | - | prop.d_armchair.mesh.readable | read/write on |
| PASS | - | - | - | prop.d_armchair.mesh.normals_uv | ok |
| PASS | - | - | - | prop.d_armchair.materials | 1 slot(s), 0 missing; shaders Shader Graphs/glTF-pbrMetallicRoughness |
| INFO | - | - | - | prop.d_armchair.texture.House_Props_Diffuse.png | 128x128 (not an imported texture) |
| PASS | - | - | - | prop.d_armchair.scale | uniform positive |
| PASS | - | - | - | prop.d_armchair.missing_scripts | 0 |
| PASS | - | - | - | prop.hero_gary.model | Assets/OfficeChairChaos/Models/hero_gary.prefab |
| PASS | - | - | - | prop.hero_gary.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | prop.hero_gary.mesh.size | 7866 verts, 9144 tris |
| PASS | - | - | - | prop.hero_gary.mesh.readable | read/write on |
| PASS | - | - | - | prop.hero_gary.mesh.normals_uv | ok |
| PASS | - | - | - | prop.hero_gary.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | - | - | - | prop.hero_gary.texture.hero_gary_albedo | 1024x1024 max 1024 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | - | - | - | prop.hero_gary.scale | uniform positive |
| PASS | - | - | - | prop.hero_gary.missing_scripts | 0 |
| PASS | - | - | - | prop.hero_dj_booth.model | Assets/OfficeChairChaos/Models/hero_dj_booth.prefab |
| PASS | - | - | - | prop.hero_dj_booth.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | prop.hero_dj_booth.mesh.size | 4766 verts, 4922 tris |
| PASS | - | - | - | prop.hero_dj_booth.mesh.readable | read/write on |
| PASS | - | - | - | prop.hero_dj_booth.mesh.normals_uv | ok |
| PASS | - | - | - | prop.hero_dj_booth.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | - | - | - | prop.hero_dj_booth.texture.hero_dj_booth_albedo | 1024x1024 max 1024 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | - | - | - | prop.hero_dj_booth.scale | uniform positive |
| PASS | - | - | - | prop.hero_dj_booth.missing_scripts | 0 |
| PASS | - | - | - | prop.hero_satellite.model | Assets/OfficeChairChaos/Models/hero_satellite.prefab |
| PASS | - | - | - | prop.hero_satellite.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | prop.hero_satellite.mesh.size | 4486 verts, 4924 tris |
| PASS | - | - | - | prop.hero_satellite.mesh.readable | read/write on |
| PASS | - | - | - | prop.hero_satellite.mesh.normals_uv | ok |
| PASS | - | - | - | prop.hero_satellite.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | - | - | - | prop.hero_satellite.texture.hero_satellite_albedo | 1024x1024 max 1024 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | - | - | - | prop.hero_satellite.scale | uniform positive |
| PASS | - | - | - | prop.hero_satellite.missing_scripts | 0 |
| PASS | - | - | - | prop.hero_pizza_slice.model | Assets/OfficeChairChaos/Models/hero_pizza_slice.prefab |
| PASS | - | - | - | prop.hero_pizza_slice.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | prop.hero_pizza_slice.mesh.size | 3422 verts, 4606 tris |
| PASS | - | - | - | prop.hero_pizza_slice.mesh.readable | read/write on |
| PASS | - | - | - | prop.hero_pizza_slice.mesh.normals_uv | ok |
| PASS | - | - | - | prop.hero_pizza_slice.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | - | - | - | prop.hero_pizza_slice.texture.hero_pizza_slice_albedo | 1024x1024 max 1024 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | - | - | - | prop.hero_pizza_slice.scale | uniform positive |
| PASS | - | - | - | prop.hero_pizza_slice.missing_scripts | 0 |
| PASS | - | - | - | prop.hero_mascot.model | Assets/OfficeChairChaos/Models/hero_mascot.prefab |
| PASS | - | - | - | prop.hero_mascot.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | prop.hero_mascot.mesh.size | 3440 verts, 4606 tris |
| PASS | - | - | - | prop.hero_mascot.mesh.readable | read/write on |
| PASS | - | - | - | prop.hero_mascot.mesh.normals_uv | ok |
| PASS | - | - | - | prop.hero_mascot.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | - | - | - | prop.hero_mascot.texture.hero_mascot_albedo | 1024x1024 max 1024 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | - | - | - | prop.hero_mascot.scale | uniform positive |
| PASS | - | - | - | prop.hero_mascot.missing_scripts | 0 |
| PASS | - | - | - | prop.hero_extinguisher.model | Assets/OfficeChairChaos/Models/hero_extinguisher.prefab |
| PASS | - | - | - | prop.hero_extinguisher.mesh.refs | 1 mesh(es), 0 missing |
| INFO | - | - | - | prop.hero_extinguisher.mesh.size | 2197 verts, 2494 tris |
| PASS | - | - | - | prop.hero_extinguisher.mesh.readable | read/write on |
| PASS | - | - | - | prop.hero_extinguisher.mesh.normals_uv | ok |
| PASS | - | - | - | prop.hero_extinguisher.materials | 1 slot(s), 0 missing; shaders Universal Render Pipeline/Lit |
| PASS | - | - | - | prop.hero_extinguisher.texture.hero_extinguisher_albedo | 512x512 max 512 Compressed mip True Bilinear aniso 1 srgb True / WebGL default |
| PASS | - | - | - | prop.hero_extinguisher.scale | uniform positive |
| PASS | - | - | - | prop.hero_extinguisher.missing_scripts | 0 |
| INFO | - | - | - | quality.Mobile.skinWeights | skinWeights 4 |
| INFO | - | - | - | quality.Mobile.render | aa 4 shadows 2 shadowDist 40 aniso 1 mipLimit 0 lodBias 1 / Mobile_RPAsset msaa 4 renderScale 1 shadowDist 50 hdr 0 |
| INFO | - | - | - | quality.PC.skinWeights | skinWeights 4 |
| INFO | - | - | - | quality.PC.render | aa 0 shadows 2 shadowDist 40 aniso 2 mipLimit 0 lodBias 2 / PC_RPAsset msaa 4 renderScale 1 shadowDist 50 hdr 1 |
| INFO | - | - | - | quality.platform_defaults | Standalone -> PC  WebGL -> Mobile  / editor now Mobile (skinWeights 4) |
| INFO | - | - | - | player.settings | colorSpace Linear gpuSkinning True meshDeformation GPUBatched / WebGL APIs OpenGLES3 |
