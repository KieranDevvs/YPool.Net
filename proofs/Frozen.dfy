include "Kernel.dfy"

// The cue spin, the break's extra power, friction, the cushion bounce, the strike, the lookup tables and the table itself, as
// they were on 23 December 2026 (but not how a break's power varies, which is T25's). T31 and T39 say the game keeps to them: SameAsFrozen.dfy proves that it does. Don't change this
// file unless the game is meant to feel or look different.

module FrozenAngleTables {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes

  function Cosines(place: int): int32
    requires 0 <= place < 512
  {
    if place < 256 then
      if place < 128 then
        if place < 64 then
          if place < 32 then
            if place < 16 then
              if place < 8 then
                if place < 4 then
                  if place < 2 then
                    if place < 1 then
                      65536
                    else
                      65531
                  else
                    if place < 3 then
                      65516
                    else
                      65492
                else
                  if place < 6 then
                    if place < 5 then
                      65457
                    else
                      65413
                  else
                    if place < 7 then
                      65358
                    else
                      65294
              else
                if place < 12 then
                  if place < 10 then
                    if place < 9 then
                      65220
                    else
                      65137
                  else
                    if place < 11 then
                      65043
                    else
                      64940
                else
                  if place < 14 then
                    if place < 13 then
                      64827
                    else
                      64704
                  else
                    if place < 15 then
                      64571
                    else
                      64429
            else
              if place < 24 then
                if place < 20 then
                  if place < 18 then
                    if place < 17 then
                      64277
                    else
                      64115
                  else
                    if place < 19 then
                      63944
                    else
                      63763
                else
                  if place < 22 then
                    if place < 21 then
                      63572
                    else
                      63372
                  else
                    if place < 23 then
                      63162
                    else
                      62943
              else
                if place < 28 then
                  if place < 26 then
                    if place < 25 then
                      62714
                    else
                      62476
                  else
                    if place < 27 then
                      62228
                    else
                      61971
                else
                  if place < 30 then
                    if place < 29 then
                      61705
                    else
                      61429
                  else
                    if place < 31 then
                      61145
                    else
                      60851
          else
            if place < 48 then
              if place < 40 then
                if place < 36 then
                  if place < 34 then
                    if place < 33 then
                      60547
                    else
                      60235
                  else
                    if place < 35 then
                      59914
                    else
                      59583
                else
                  if place < 38 then
                    if place < 37 then
                      59244
                    else
                      58896
                  else
                    if place < 39 then
                      58538
                    else
                      58172
              else
                if place < 44 then
                  if place < 42 then
                    if place < 41 then
                      57798
                    else
                      57414
                  else
                    if place < 43 then
                      57022
                    else
                      56621
                else
                  if place < 46 then
                    if place < 45 then
                      56212
                    else
                      55794
                  else
                    if place < 47 then
                      55368
                    else
                      54934
            else
              if place < 56 then
                if place < 52 then
                  if place < 50 then
                    if place < 49 then
                      54491
                    else
                      54040
                  else
                    if place < 51 then
                      53581
                    else
                      53114
                else
                  if place < 54 then
                    if place < 53 then
                      52639
                    else
                      52156
                  else
                    if place < 55 then
                      51665
                    else
                      51166
              else
                if place < 60 then
                  if place < 58 then
                    if place < 57 then
                      50660
                    else
                      50146
                  else
                    if place < 59 then
                      49624
                    else
                      49095
                else
                  if place < 62 then
                    if place < 61 then
                      48559
                    else
                      48015
                  else
                    if place < 63 then
                      47464
                    else
                      46906
        else
          if place < 96 then
            if place < 80 then
              if place < 72 then
                if place < 68 then
                  if place < 66 then
                    if place < 65 then
                      46341
                    else
                      45769
                  else
                    if place < 67 then
                      45190
                    else
                      44604
                else
                  if place < 70 then
                    if place < 69 then
                      44011
                    else
                      43412
                  else
                    if place < 71 then
                      42806
                    else
                      42194
              else
                if place < 76 then
                  if place < 74 then
                    if place < 73 then
                      41576
                    else
                      40951
                  else
                    if place < 75 then
                      40320
                    else
                      39683
                else
                  if place < 78 then
                    if place < 77 then
                      39040
                    else
                      38391
                  else
                    if place < 79 then
                      37736
                    else
                      37076
            else
              if place < 88 then
                if place < 84 then
                  if place < 82 then
                    if place < 81 then
                      36410
                    else
                      35738
                  else
                    if place < 83 then
                      35062
                    else
                      34380
                else
                  if place < 86 then
                    if place < 85 then
                      33692
                    else
                      33000
                  else
                    if place < 87 then
                      32303
                    else
                      31600
              else
                if place < 92 then
                  if place < 90 then
                    if place < 89 then
                      30893
                    else
                      30182
                  else
                    if place < 91 then
                      29466
                    else
                      28745
                else
                  if place < 94 then
                    if place < 93 then
                      28020
                    else
                      27291
                  else
                    if place < 95 then
                      26558
                    else
                      25821
          else
            if place < 112 then
              if place < 104 then
                if place < 100 then
                  if place < 98 then
                    if place < 97 then
                      25080
                    else
                      24335
                  else
                    if place < 99 then
                      23586
                    else
                      22834
                else
                  if place < 102 then
                    if place < 101 then
                      22078
                    else
                      21320
                  else
                    if place < 103 then
                      20557
                    else
                      19792
              else
                if place < 108 then
                  if place < 106 then
                    if place < 105 then
                      19024
                    else
                      18253
                  else
                    if place < 107 then
                      17479
                    else
                      16703
                else
                  if place < 110 then
                    if place < 109 then
                      15924
                    else
                      15143
                  else
                    if place < 111 then
                      14359
                    else
                      13573
            else
              if place < 120 then
                if place < 116 then
                  if place < 114 then
                    if place < 113 then
                      12785
                    else
                      11996
                  else
                    if place < 115 then
                      11204
                    else
                      10411
                else
                  if place < 118 then
                    if place < 117 then
                      9616
                    else
                      8820
                  else
                    if place < 119 then
                      8022
                    else
                      7224
              else
                if place < 124 then
                  if place < 122 then
                    if place < 121 then
                      6424
                    else
                      5623
                  else
                    if place < 123 then
                      4821
                    else
                      4019
                else
                  if place < 126 then
                    if place < 125 then
                      3216
                    else
                      2412
                  else
                    if place < 127 then
                      1608
                    else
                      804
      else
        if place < 192 then
          if place < 160 then
            if place < 144 then
              if place < 136 then
                if place < 132 then
                  if place < 130 then
                    if place < 129 then
                      0
                    else
                      (-803)
                  else
                    if place < 131 then
                      (-1607)
                    else
                      (-2411)
                else
                  if place < 134 then
                    if place < 133 then
                      (-3215)
                    else
                      (-4018)
                  else
                    if place < 135 then
                      (-4820)
                    else
                      (-5622)
              else
                if place < 140 then
                  if place < 138 then
                    if place < 137 then
                      (-6423)
                    else
                      (-7223)
                  else
                    if place < 139 then
                      (-8021)
                    else
                      (-8819)
                else
                  if place < 142 then
                    if place < 141 then
                      (-9615)
                    else
                      (-10410)
                  else
                    if place < 143 then
                      (-11203)
                    else
                      (-11995)
            else
              if place < 152 then
                if place < 148 then
                  if place < 146 then
                    if place < 145 then
                      (-12784)
                    else
                      (-13572)
                  else
                    if place < 147 then
                      (-14358)
                    else
                      (-15142)
                else
                  if place < 150 then
                    if place < 149 then
                      (-15923)
                    else
                      (-16702)
                  else
                    if place < 151 then
                      (-17478)
                    else
                      (-18252)
              else
                if place < 156 then
                  if place < 154 then
                    if place < 153 then
                      (-19023)
                    else
                      (-19791)
                  else
                    if place < 155 then
                      (-20556)
                    else
                      (-21319)
                else
                  if place < 158 then
                    if place < 157 then
                      (-22077)
                    else
                      (-22833)
                  else
                    if place < 159 then
                      (-23585)
                    else
                      (-24334)
          else
            if place < 176 then
              if place < 168 then
                if place < 164 then
                  if place < 162 then
                    if place < 161 then
                      (-25079)
                    else
                      (-25820)
                  else
                    if place < 163 then
                      (-26557)
                    else
                      (-27290)
                else
                  if place < 166 then
                    if place < 165 then
                      (-28019)
                    else
                      (-28744)
                  else
                    if place < 167 then
                      (-29465)
                    else
                      (-30181)
              else
                if place < 172 then
                  if place < 170 then
                    if place < 169 then
                      (-30892)
                    else
                      (-31599)
                  else
                    if place < 171 then
                      (-32302)
                    else
                      (-32999)
                else
                  if place < 174 then
                    if place < 173 then
                      (-33691)
                    else
                      (-34379)
                  else
                    if place < 175 then
                      (-35061)
                    else
                      (-35737)
            else
              if place < 184 then
                if place < 180 then
                  if place < 178 then
                    if place < 177 then
                      (-36409)
                    else
                      (-37075)
                  else
                    if place < 179 then
                      (-37735)
                    else
                      (-38390)
                else
                  if place < 182 then
                    if place < 181 then
                      (-39039)
                    else
                      (-39682)
                  else
                    if place < 183 then
                      (-40319)
                    else
                      (-40950)
              else
                if place < 188 then
                  if place < 186 then
                    if place < 185 then
                      (-41575)
                    else
                      (-42193)
                  else
                    if place < 187 then
                      (-42805)
                    else
                      (-43411)
                else
                  if place < 190 then
                    if place < 189 then
                      (-44010)
                    else
                      (-44603)
                  else
                    if place < 191 then
                      (-45189)
                    else
                      (-45768)
        else
          if place < 224 then
            if place < 208 then
              if place < 200 then
                if place < 196 then
                  if place < 194 then
                    if place < 193 then
                      (-46340)
                    else
                      (-46905)
                  else
                    if place < 195 then
                      (-47463)
                    else
                      (-48014)
                else
                  if place < 198 then
                    if place < 197 then
                      (-48558)
                    else
                      (-49094)
                  else
                    if place < 199 then
                      (-49623)
                    else
                      (-50145)
              else
                if place < 204 then
                  if place < 202 then
                    if place < 201 then
                      (-50659)
                    else
                      (-51165)
                  else
                    if place < 203 then
                      (-51664)
                    else
                      (-52155)
                else
                  if place < 206 then
                    if place < 205 then
                      (-52638)
                    else
                      (-53113)
                  else
                    if place < 207 then
                      (-53580)
                    else
                      (-54039)
            else
              if place < 216 then
                if place < 212 then
                  if place < 210 then
                    if place < 209 then
                      (-54490)
                    else
                      (-54933)
                  else
                    if place < 211 then
                      (-55367)
                    else
                      (-55793)
                else
                  if place < 214 then
                    if place < 213 then
                      (-56211)
                    else
                      (-56620)
                  else
                    if place < 215 then
                      (-57021)
                    else
                      (-57413)
              else
                if place < 220 then
                  if place < 218 then
                    if place < 217 then
                      (-57797)
                    else
                      (-58171)
                  else
                    if place < 219 then
                      (-58537)
                    else
                      (-58895)
                else
                  if place < 222 then
                    if place < 221 then
                      (-59243)
                    else
                      (-59582)
                  else
                    if place < 223 then
                      (-59913)
                    else
                      (-60234)
          else
            if place < 240 then
              if place < 232 then
                if place < 228 then
                  if place < 226 then
                    if place < 225 then
                      (-60546)
                    else
                      (-60850)
                  else
                    if place < 227 then
                      (-61144)
                    else
                      (-61428)
                else
                  if place < 230 then
                    if place < 229 then
                      (-61704)
                    else
                      (-61970)
                  else
                    if place < 231 then
                      (-62227)
                    else
                      (-62475)
              else
                if place < 236 then
                  if place < 234 then
                    if place < 233 then
                      (-62713)
                    else
                      (-62942)
                  else
                    if place < 235 then
                      (-63161)
                    else
                      (-63371)
                else
                  if place < 238 then
                    if place < 237 then
                      (-63571)
                    else
                      (-63762)
                  else
                    if place < 239 then
                      (-63943)
                    else
                      (-64114)
            else
              if place < 248 then
                if place < 244 then
                  if place < 242 then
                    if place < 241 then
                      (-64276)
                    else
                      (-64428)
                  else
                    if place < 243 then
                      (-64570)
                    else
                      (-64703)
                else
                  if place < 246 then
                    if place < 245 then
                      (-64826)
                    else
                      (-64939)
                  else
                    if place < 247 then
                      (-65042)
                    else
                      (-65136)
              else
                if place < 252 then
                  if place < 250 then
                    if place < 249 then
                      (-65219)
                    else
                      (-65293)
                  else
                    if place < 251 then
                      (-65357)
                    else
                      (-65412)
                else
                  if place < 254 then
                    if place < 253 then
                      (-65456)
                    else
                      (-65491)
                  else
                    if place < 255 then
                      (-65515)
                    else
                      (-65530)
    else
      if place < 384 then
        if place < 320 then
          if place < 288 then
            if place < 272 then
              if place < 264 then
                if place < 260 then
                  if place < 258 then
                    if place < 257 then
                      (-65536)
                    else
                      (-65530)
                  else
                    if place < 259 then
                      (-65515)
                    else
                      (-65491)
                else
                  if place < 262 then
                    if place < 261 then
                      (-65456)
                    else
                      (-65412)
                  else
                    if place < 263 then
                      (-65357)
                    else
                      (-65293)
              else
                if place < 268 then
                  if place < 266 then
                    if place < 265 then
                      (-65219)
                    else
                      (-65136)
                  else
                    if place < 267 then
                      (-65042)
                    else
                      (-64939)
                else
                  if place < 270 then
                    if place < 269 then
                      (-64826)
                    else
                      (-64703)
                  else
                    if place < 271 then
                      (-64570)
                    else
                      (-64428)
            else
              if place < 280 then
                if place < 276 then
                  if place < 274 then
                    if place < 273 then
                      (-64276)
                    else
                      (-64114)
                  else
                    if place < 275 then
                      (-63943)
                    else
                      (-63762)
                else
                  if place < 278 then
                    if place < 277 then
                      (-63571)
                    else
                      (-63371)
                  else
                    if place < 279 then
                      (-63161)
                    else
                      (-62942)
              else
                if place < 284 then
                  if place < 282 then
                    if place < 281 then
                      (-62713)
                    else
                      (-62475)
                  else
                    if place < 283 then
                      (-62227)
                    else
                      (-61970)
                else
                  if place < 286 then
                    if place < 285 then
                      (-61704)
                    else
                      (-61428)
                  else
                    if place < 287 then
                      (-61144)
                    else
                      (-60850)
          else
            if place < 304 then
              if place < 296 then
                if place < 292 then
                  if place < 290 then
                    if place < 289 then
                      (-60546)
                    else
                      (-60234)
                  else
                    if place < 291 then
                      (-59913)
                    else
                      (-59582)
                else
                  if place < 294 then
                    if place < 293 then
                      (-59243)
                    else
                      (-58895)
                  else
                    if place < 295 then
                      (-58537)
                    else
                      (-58171)
              else
                if place < 300 then
                  if place < 298 then
                    if place < 297 then
                      (-57797)
                    else
                      (-57413)
                  else
                    if place < 299 then
                      (-57021)
                    else
                      (-56620)
                else
                  if place < 302 then
                    if place < 301 then
                      (-56211)
                    else
                      (-55793)
                  else
                    if place < 303 then
                      (-55367)
                    else
                      (-54933)
            else
              if place < 312 then
                if place < 308 then
                  if place < 306 then
                    if place < 305 then
                      (-54490)
                    else
                      (-54039)
                  else
                    if place < 307 then
                      (-53580)
                    else
                      (-53113)
                else
                  if place < 310 then
                    if place < 309 then
                      (-52638)
                    else
                      (-52155)
                  else
                    if place < 311 then
                      (-51664)
                    else
                      (-51165)
              else
                if place < 316 then
                  if place < 314 then
                    if place < 313 then
                      (-50659)
                    else
                      (-50145)
                  else
                    if place < 315 then
                      (-49623)
                    else
                      (-49094)
                else
                  if place < 318 then
                    if place < 317 then
                      (-48558)
                    else
                      (-48014)
                  else
                    if place < 319 then
                      (-47463)
                    else
                      (-46905)
        else
          if place < 352 then
            if place < 336 then
              if place < 328 then
                if place < 324 then
                  if place < 322 then
                    if place < 321 then
                      (-46340)
                    else
                      (-45768)
                  else
                    if place < 323 then
                      (-45189)
                    else
                      (-44603)
                else
                  if place < 326 then
                    if place < 325 then
                      (-44010)
                    else
                      (-43411)
                  else
                    if place < 327 then
                      (-42805)
                    else
                      (-42193)
              else
                if place < 332 then
                  if place < 330 then
                    if place < 329 then
                      (-41575)
                    else
                      (-40950)
                  else
                    if place < 331 then
                      (-40319)
                    else
                      (-39682)
                else
                  if place < 334 then
                    if place < 333 then
                      (-39039)
                    else
                      (-38390)
                  else
                    if place < 335 then
                      (-37735)
                    else
                      (-37075)
            else
              if place < 344 then
                if place < 340 then
                  if place < 338 then
                    if place < 337 then
                      (-36409)
                    else
                      (-35737)
                  else
                    if place < 339 then
                      (-35061)
                    else
                      (-34379)
                else
                  if place < 342 then
                    if place < 341 then
                      (-33691)
                    else
                      (-32999)
                  else
                    if place < 343 then
                      (-32302)
                    else
                      (-31599)
              else
                if place < 348 then
                  if place < 346 then
                    if place < 345 then
                      (-30892)
                    else
                      (-30181)
                  else
                    if place < 347 then
                      (-29465)
                    else
                      (-28744)
                else
                  if place < 350 then
                    if place < 349 then
                      (-28019)
                    else
                      (-27290)
                  else
                    if place < 351 then
                      (-26557)
                    else
                      (-25820)
          else
            if place < 368 then
              if place < 360 then
                if place < 356 then
                  if place < 354 then
                    if place < 353 then
                      (-25079)
                    else
                      (-24334)
                  else
                    if place < 355 then
                      (-23585)
                    else
                      (-22833)
                else
                  if place < 358 then
                    if place < 357 then
                      (-22077)
                    else
                      (-21319)
                  else
                    if place < 359 then
                      (-20556)
                    else
                      (-19791)
              else
                if place < 364 then
                  if place < 362 then
                    if place < 361 then
                      (-19023)
                    else
                      (-18252)
                  else
                    if place < 363 then
                      (-17478)
                    else
                      (-16702)
                else
                  if place < 366 then
                    if place < 365 then
                      (-15923)
                    else
                      (-15142)
                  else
                    if place < 367 then
                      (-14358)
                    else
                      (-13572)
            else
              if place < 376 then
                if place < 372 then
                  if place < 370 then
                    if place < 369 then
                      (-12784)
                    else
                      (-11995)
                  else
                    if place < 371 then
                      (-11203)
                    else
                      (-10410)
                else
                  if place < 374 then
                    if place < 373 then
                      (-9615)
                    else
                      (-8819)
                  else
                    if place < 375 then
                      (-8021)
                    else
                      (-7223)
              else
                if place < 380 then
                  if place < 378 then
                    if place < 377 then
                      (-6423)
                    else
                      (-5622)
                  else
                    if place < 379 then
                      (-4820)
                    else
                      (-4018)
                else
                  if place < 382 then
                    if place < 381 then
                      (-3215)
                    else
                      (-2411)
                  else
                    if place < 383 then
                      (-1607)
                    else
                      (-803)
      else
        if place < 448 then
          if place < 416 then
            if place < 400 then
              if place < 392 then
                if place < 388 then
                  if place < 386 then
                    if place < 385 then
                      0
                    else
                      804
                  else
                    if place < 387 then
                      1608
                    else
                      2412
                else
                  if place < 390 then
                    if place < 389 then
                      3216
                    else
                      4019
                  else
                    if place < 391 then
                      4821
                    else
                      5623
              else
                if place < 396 then
                  if place < 394 then
                    if place < 393 then
                      6424
                    else
                      7224
                  else
                    if place < 395 then
                      8022
                    else
                      8820
                else
                  if place < 398 then
                    if place < 397 then
                      9616
                    else
                      10411
                  else
                    if place < 399 then
                      11204
                    else
                      11996
            else
              if place < 408 then
                if place < 404 then
                  if place < 402 then
                    if place < 401 then
                      12785
                    else
                      13573
                  else
                    if place < 403 then
                      14359
                    else
                      15143
                else
                  if place < 406 then
                    if place < 405 then
                      15924
                    else
                      16703
                  else
                    if place < 407 then
                      17479
                    else
                      18253
              else
                if place < 412 then
                  if place < 410 then
                    if place < 409 then
                      19024
                    else
                      19792
                  else
                    if place < 411 then
                      20557
                    else
                      21320
                else
                  if place < 414 then
                    if place < 413 then
                      22078
                    else
                      22834
                  else
                    if place < 415 then
                      23586
                    else
                      24335
          else
            if place < 432 then
              if place < 424 then
                if place < 420 then
                  if place < 418 then
                    if place < 417 then
                      25080
                    else
                      25821
                  else
                    if place < 419 then
                      26558
                    else
                      27291
                else
                  if place < 422 then
                    if place < 421 then
                      28020
                    else
                      28745
                  else
                    if place < 423 then
                      29466
                    else
                      30182
              else
                if place < 428 then
                  if place < 426 then
                    if place < 425 then
                      30893
                    else
                      31600
                  else
                    if place < 427 then
                      32303
                    else
                      33000
                else
                  if place < 430 then
                    if place < 429 then
                      33692
                    else
                      34380
                  else
                    if place < 431 then
                      35062
                    else
                      35738
            else
              if place < 440 then
                if place < 436 then
                  if place < 434 then
                    if place < 433 then
                      36410
                    else
                      37076
                  else
                    if place < 435 then
                      37736
                    else
                      38391
                else
                  if place < 438 then
                    if place < 437 then
                      39040
                    else
                      39683
                  else
                    if place < 439 then
                      40320
                    else
                      40951
              else
                if place < 444 then
                  if place < 442 then
                    if place < 441 then
                      41576
                    else
                      42194
                  else
                    if place < 443 then
                      42806
                    else
                      43412
                else
                  if place < 446 then
                    if place < 445 then
                      44011
                    else
                      44604
                  else
                    if place < 447 then
                      45190
                    else
                      45769
        else
          if place < 480 then
            if place < 464 then
              if place < 456 then
                if place < 452 then
                  if place < 450 then
                    if place < 449 then
                      46341
                    else
                      46906
                  else
                    if place < 451 then
                      47464
                    else
                      48015
                else
                  if place < 454 then
                    if place < 453 then
                      48559
                    else
                      49095
                  else
                    if place < 455 then
                      49624
                    else
                      50146
              else
                if place < 460 then
                  if place < 458 then
                    if place < 457 then
                      50660
                    else
                      51166
                  else
                    if place < 459 then
                      51665
                    else
                      52156
                else
                  if place < 462 then
                    if place < 461 then
                      52639
                    else
                      53114
                  else
                    if place < 463 then
                      53581
                    else
                      54040
            else
              if place < 472 then
                if place < 468 then
                  if place < 466 then
                    if place < 465 then
                      54491
                    else
                      54934
                  else
                    if place < 467 then
                      55368
                    else
                      55794
                else
                  if place < 470 then
                    if place < 469 then
                      56212
                    else
                      56621
                  else
                    if place < 471 then
                      57022
                    else
                      57414
              else
                if place < 476 then
                  if place < 474 then
                    if place < 473 then
                      57798
                    else
                      58172
                  else
                    if place < 475 then
                      58538
                    else
                      58896
                else
                  if place < 478 then
                    if place < 477 then
                      59244
                    else
                      59583
                  else
                    if place < 479 then
                      59914
                    else
                      60235
          else
            if place < 496 then
              if place < 488 then
                if place < 484 then
                  if place < 482 then
                    if place < 481 then
                      60547
                    else
                      60851
                  else
                    if place < 483 then
                      61145
                    else
                      61429
                else
                  if place < 486 then
                    if place < 485 then
                      61705
                    else
                      61971
                  else
                    if place < 487 then
                      62228
                    else
                      62476
              else
                if place < 492 then
                  if place < 490 then
                    if place < 489 then
                      62714
                    else
                      62943
                  else
                    if place < 491 then
                      63162
                    else
                      63372
                else
                  if place < 494 then
                    if place < 493 then
                      63572
                    else
                      63763
                  else
                    if place < 495 then
                      63944
                    else
                      64115
            else
              if place < 504 then
                if place < 500 then
                  if place < 498 then
                    if place < 497 then
                      64277
                    else
                      64429
                  else
                    if place < 499 then
                      64571
                    else
                      64704
                else
                  if place < 502 then
                    if place < 501 then
                      64827
                    else
                      64940
                  else
                    if place < 503 then
                      65043
                    else
                      65137
              else
                if place < 508 then
                  if place < 506 then
                    if place < 505 then
                      65220
                    else
                      65294
                  else
                    if place < 507 then
                      65358
                    else
                      65413
                else
                  if place < 510 then
                    if place < 509 then
                      65457
                    else
                      65492
                  else
                    if place < 511 then
                      65516
                    else
                      65531
  }

  function Tangents(place: int): int32
    requires 0 <= place < 256
  {
    if place < 128 then
      if place < 64 then
        if place < 32 then
          if place < 16 then
            if place < 8 then
              if place < 4 then
                if place < 2 then
                  if place < 1 then
                    0
                  else
                    804
                else
                  if place < 3 then
                    1609
                  else
                    2414
              else
                if place < 6 then
                  if place < 5 then
                    3220
                  else
                    4026
                else
                  if place < 7 then
                    4834
                  else
                    5644
            else
              if place < 12 then
                if place < 10 then
                  if place < 9 then
                    6455
                  else
                    7268
                else
                  if place < 11 then
                    8083
                  else
                    8901
              else
                if place < 14 then
                  if place < 13 then
                    9721
                  else
                    10545
                else
                  if place < 15 then
                    11372
                  else
                    12202
          else
            if place < 24 then
              if place < 20 then
                if place < 18 then
                  if place < 17 then
                    13036
                  else
                    13874
                else
                  if place < 19 then
                    14717
                  else
                    15564
              else
                if place < 22 then
                  if place < 21 then
                    16416
                  else
                    17273
                else
                  if place < 23 then
                    18136
                  else
                    19005
            else
              if place < 28 then
                if place < 26 then
                  if place < 25 then
                    19880
                  else
                    20762
                else
                  if place < 27 then
                    21650
                  else
                    22546
              else
                if place < 30 then
                  if place < 29 then
                    23449
                  else
                    24360
                else
                  if place < 31 then
                    25280
                  else
                    26208
        else
          if place < 48 then
            if place < 40 then
              if place < 36 then
                if place < 34 then
                  if place < 33 then
                    27146
                  else
                    28093
                else
                  if place < 35 then
                    29050
                  else
                    30018
              else
                if place < 38 then
                  if place < 37 then
                    30996
                  else
                    31986
                else
                  if place < 39 then
                    32988
                  else
                    34002
            else
              if place < 44 then
                if place < 42 then
                  if place < 41 then
                    35030
                  else
                    36071
                else
                  if place < 43 then
                    37126
                  else
                    38196
              else
                if place < 46 then
                  if place < 45 then
                    39281
                  else
                    40382
                else
                  if place < 47 then
                    41500
                  else
                    42636
          else
            if place < 56 then
              if place < 52 then
                if place < 50 then
                  if place < 49 then
                    43790
                  else
                    44963
                else
                  if place < 51 then
                    46156
                  else
                    47369
              else
                if place < 54 then
                  if place < 53 then
                    48605
                  else
                    49863
                else
                  if place < 55 then
                    51145
                  else
                    52451
            else
              if place < 60 then
                if place < 58 then
                  if place < 57 then
                    53784
                  else
                    55144
                else
                  if place < 59 then
                    56532
                  else
                    57950
              else
                if place < 62 then
                  if place < 61 then
                    59398
                  else
                    60880
                else
                  if place < 63 then
                    62395
                  else
                    63947
      else
        if place < 96 then
          if place < 80 then
            if place < 72 then
              if place < 68 then
                if place < 66 then
                  if place < 65 then
                    65536
                  else
                    67165
                else
                  if place < 67 then
                    68835
                  else
                    70548
              else
                if place < 70 then
                  if place < 69 then
                    72308
                  else
                    74116
                else
                  if place < 71 then
                    75974
                  else
                    77887
            else
              if place < 76 then
                if place < 74 then
                  if place < 73 then
                    79856
                  else
                    81885
                else
                  if place < 75 then
                    83977
                  else
                    86135
              else
                if place < 78 then
                  if place < 77 then
                    88365
                  else
                    90670
                else
                  if place < 79 then
                    93054
                  else
                    95523
          else
            if place < 88 then
              if place < 84 then
                if place < 82 then
                  if place < 81 then
                    98082
                  else
                    100736
                else
                  if place < 83 then
                    103493
                  else
                    106358
              else
                if place < 86 then
                  if place < 85 then
                    109340
                  else
                    112447
                else
                  if place < 87 then
                    115687
                  else
                    119071
            else
              if place < 92 then
                if place < 90 then
                  if place < 89 then
                    122609
                  else
                    126314
                else
                  if place < 91 then
                    130198
                  else
                    134276
              else
                if place < 94 then
                  if place < 93 then
                    138564
                  else
                    143081
                else
                  if place < 95 then
                    147847
                  else
                    152884
        else
          if place < 112 then
            if place < 104 then
              if place < 100 then
                if place < 98 then
                  if place < 97 then
                    158218
                  else
                    163878
                else
                  if place < 99 then
                    169896
                  else
                    176309
              else
                if place < 102 then
                  if place < 101 then
                    183161
                  else
                    190499
                else
                  if place < 103 then
                    198380
                  else
                    206870
            else
              if place < 108 then
                if place < 106 then
                  if place < 105 then
                    216043
                  else
                    225990
                else
                  if place < 107 then
                    236817
                  else
                    248648
              else
                if place < 110 then
                  if place < 109 then
                    261634
                  else
                    275959
                else
                  if place < 111 then
                    291845
                  else
                    309568
          else
            if place < 120 then
              if place < 116 then
                if place < 114 then
                  if place < 113 then
                    329472
                  else
                    351993
                else
                  if place < 115 then
                    377693
                  else
                    407305
              else
                if place < 118 then
                  if place < 117 then
                    441808
                  else
                    482534
                else
                  if place < 119 then
                    531352
                  else
                    590958
            else
              if place < 124 then
                if place < 122 then
                  if place < 121 then
                    665398
                  else
                    761030
                else
                  if place < 123 then
                    888450
                  else
                    1066730
              else
                if place < 126 then
                  if place < 125 then
                    1334016
                  else
                    1779314
                else
                  if place < 127 then
                    2669641
                  else
                    5340086
    else
      if place < 192 then
        if place < 160 then
          if place < 144 then
            if place < 136 then
              if place < 132 then
                if place < 130 then
                  if place < 129 then
                    (-2147483647)
                  else
                    (-5340085)
                else
                  if place < 131 then
                    (-2669640)
                  else
                    (-1779313)
              else
                if place < 134 then
                  if place < 133 then
                    (-1334015)
                  else
                    (-1066729)
                else
                  if place < 135 then
                    (-888449)
                  else
                    (-761029)
            else
              if place < 140 then
                if place < 138 then
                  if place < 137 then
                    (-665397)
                  else
                    (-590957)
                else
                  if place < 139 then
                    (-531351)
                  else
                    (-482533)
              else
                if place < 142 then
                  if place < 141 then
                    (-441807)
                  else
                    (-407304)
                else
                  if place < 143 then
                    (-377692)
                  else
                    (-351992)
          else
            if place < 152 then
              if place < 148 then
                if place < 146 then
                  if place < 145 then
                    (-329471)
                  else
                    (-309567)
                else
                  if place < 147 then
                    (-291844)
                  else
                    (-275958)
              else
                if place < 150 then
                  if place < 149 then
                    (-261633)
                  else
                    (-248647)
                else
                  if place < 151 then
                    (-236816)
                  else
                    (-225989)
            else
              if place < 156 then
                if place < 154 then
                  if place < 153 then
                    (-216042)
                  else
                    (-206869)
                else
                  if place < 155 then
                    (-198379)
                  else
                    (-190498)
              else
                if place < 158 then
                  if place < 157 then
                    (-183160)
                  else
                    (-176308)
                else
                  if place < 159 then
                    (-169895)
                  else
                    (-163877)
        else
          if place < 176 then
            if place < 168 then
              if place < 164 then
                if place < 162 then
                  if place < 161 then
                    (-158217)
                  else
                    (-152883)
                else
                  if place < 163 then
                    (-147846)
                  else
                    (-143080)
              else
                if place < 166 then
                  if place < 165 then
                    (-138563)
                  else
                    (-134275)
                else
                  if place < 167 then
                    (-130197)
                  else
                    (-126313)
            else
              if place < 172 then
                if place < 170 then
                  if place < 169 then
                    (-122608)
                  else
                    (-119070)
                else
                  if place < 171 then
                    (-115686)
                  else
                    (-112446)
              else
                if place < 174 then
                  if place < 173 then
                    (-109339)
                  else
                    (-106357)
                else
                  if place < 175 then
                    (-103492)
                  else
                    (-100735)
          else
            if place < 184 then
              if place < 180 then
                if place < 178 then
                  if place < 177 then
                    (-98081)
                  else
                    (-95522)
                else
                  if place < 179 then
                    (-93053)
                  else
                    (-90669)
              else
                if place < 182 then
                  if place < 181 then
                    (-88364)
                  else
                    (-86134)
                else
                  if place < 183 then
                    (-83976)
                  else
                    (-81884)
            else
              if place < 188 then
                if place < 186 then
                  if place < 185 then
                    (-79855)
                  else
                    (-77886)
                else
                  if place < 187 then
                    (-75973)
                  else
                    (-74115)
              else
                if place < 190 then
                  if place < 189 then
                    (-72307)
                  else
                    (-70547)
                else
                  if place < 191 then
                    (-68834)
                  else
                    (-67164)
      else
        if place < 224 then
          if place < 208 then
            if place < 200 then
              if place < 196 then
                if place < 194 then
                  if place < 193 then
                    (-65535)
                  else
                    (-63946)
                else
                  if place < 195 then
                    (-62394)
                  else
                    (-60879)
              else
                if place < 198 then
                  if place < 197 then
                    (-59397)
                  else
                    (-57949)
                else
                  if place < 199 then
                    (-56531)
                  else
                    (-55143)
            else
              if place < 204 then
                if place < 202 then
                  if place < 201 then
                    (-53783)
                  else
                    (-52450)
                else
                  if place < 203 then
                    (-51144)
                  else
                    (-49862)
              else
                if place < 206 then
                  if place < 205 then
                    (-48604)
                  else
                    (-47368)
                else
                  if place < 207 then
                    (-46155)
                  else
                    (-44962)
          else
            if place < 216 then
              if place < 212 then
                if place < 210 then
                  if place < 209 then
                    (-43789)
                  else
                    (-42635)
                else
                  if place < 211 then
                    (-41499)
                  else
                    (-40381)
              else
                if place < 214 then
                  if place < 213 then
                    (-39280)
                  else
                    (-38195)
                else
                  if place < 215 then
                    (-37125)
                  else
                    (-36070)
            else
              if place < 220 then
                if place < 218 then
                  if place < 217 then
                    (-35029)
                  else
                    (-34001)
                else
                  if place < 219 then
                    (-32987)
                  else
                    (-31985)
              else
                if place < 222 then
                  if place < 221 then
                    (-30995)
                  else
                    (-30017)
                else
                  if place < 223 then
                    (-29049)
                  else
                    (-28092)
        else
          if place < 240 then
            if place < 232 then
              if place < 228 then
                if place < 226 then
                  if place < 225 then
                    (-27145)
                  else
                    (-26207)
                else
                  if place < 227 then
                    (-25279)
                  else
                    (-24359)
              else
                if place < 230 then
                  if place < 229 then
                    (-23448)
                  else
                    (-22545)
                else
                  if place < 231 then
                    (-21649)
                  else
                    (-20761)
            else
              if place < 236 then
                if place < 234 then
                  if place < 233 then
                    (-19879)
                  else
                    (-19004)
                else
                  if place < 235 then
                    (-18135)
                  else
                    (-17272)
              else
                if place < 238 then
                  if place < 237 then
                    (-16415)
                  else
                    (-15563)
                else
                  if place < 239 then
                    (-14716)
                  else
                    (-13873)
          else
            if place < 248 then
              if place < 244 then
                if place < 242 then
                  if place < 241 then
                    (-13035)
                  else
                    (-12201)
                else
                  if place < 243 then
                    (-11371)
                  else
                    (-10544)
              else
                if place < 246 then
                  if place < 245 then
                    (-9720)
                  else
                    (-8900)
                else
                  if place < 247 then
                    (-8082)
                  else
                    (-7267)
            else
              if place < 252 then
                if place < 250 then
                  if place < 249 then
                    (-6454)
                  else
                    (-5643)
                else
                  if place < 251 then
                    (-4833)
                  else
                    (-4025)
              else
                if place < 254 then
                  if place < 253 then
                    (-3219)
                  else
                    (-2413)
                else
                  if place < 255 then
                    (-1608)
                  else
                    (-803)
  }
}

module FrozenCushionTables {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes

  const Count: int32 := 22

  function FromX(place: int): int32
    requires 0 <= place < 22
  {
    if place < 11 then
      if place < 5 then
        if place < 2 then
          if place < 1 then
            45
          else
            52
        else
          if place < 3 then
            291
          else
            if place < 4 then
              503
            else
              291
      else
        if place < 8 then
          if place < 6 then
            52
          else
            if place < 7 then
              35
            else
              43
        else
          if place < 9 then
            35
          else
            if place < 10 then
              43
            else
              263
    else
      if place < 16 then
        if place < 13 then
          if place < 12 then
            280
          else
            495
        else
          if place < 14 then
            503
          else
            if place < 15 then
              503
            else
              495
      else
        if place < 19 then
          if place < 17 then
            280
          else
            if place < 18 then
              263
            else
              263
        else
          if place < 20 then
            280
          else
            if place < 21 then
              280
            else
              263
  }

  function FromY(place: int): int32
    requires 0 <= place < 22
  {
    if place < 11 then
      if place < 5 then
        if place < 2 then
          if place < 1 then
            52
          else
            253
        else
          if place < 3 then
            253
          else
            if place < 4 then
              52
            else
              45
      else
        if place < 8 then
          if place < 6 then
            45
          else
            if place < 7 then
              43
            else
              35
        else
          if place < 9 then
            255
          else
            if place < 10 then
              263
            else
              261
    else
      if place < 16 then
        if place < 13 then
          if place < 12 then
            261
          else
            253
        else
          if place < 14 then
            245
          else
            if place < 15 then
              53
            else
              45
      else
        if place < 19 then
          if place < 17 then
            37
          else
            if place < 18 then
              37
            else
              261
        else
          if place < 20 then
            261
          else
            if place < 21 then
              37
            else
              37
  }

  function AlongX(place: int): int32
    requires 0 <= place < 22
  {
    if place < 11 then
      if place < 5 then
        if place < 2 then
          if place < 1 then
            0
          else
            1
        else
          if place < 3 then
            1
          else
            if place < 4 then
              0
            else
              1
      else
        if place < 8 then
          if place < 6 then
            1
          else
            if place < 7 then
              1
            else
              1
        else
          if place < 9 then
            1
          else
            if place < 10 then
              1
            else
              2
    else
      if place < 16 then
        if place < 13 then
          if place < 12 then
            (-2)
          else
            1
        else
          if place < 14 then
            1
          else
            if place < 15 then
              1
            else
              1
      else
        if place < 19 then
          if place < 17 then
            (-2)
          else
            if place < 18 then
              2
            else
              (-11)
        else
          if place < 20 then
            11
          else
            if place < 21 then
              11
            else
              (-11)
  }

  function AlongY(place: int): int32
    requires 0 <= place < 22
  {
    if place < 11 then
      if place < 5 then
        if place < 2 then
          if place < 1 then
            1
          else
            0
        else
          if place < 3 then
            0
          else
            if place < 4 then
              1
            else
              0
      else
        if place < 8 then
          if place < 6 then
            0
          else
            if place < 7 then
              1
            else
              1
        else
          if place < 9 then
            (-1)
          else
            if place < 10 then
              (-1)
            else
              13
    else
      if place < 16 then
        if place < 13 then
          if place < 12 then
            13
          else
            1
        else
          if place < 14 then
            1
          else
            if place < 15 then
              (-1)
            else
              (-1)
      else
        if place < 19 then
          if place < 17 then
            (-13)
          else
            if place < 18 then
              (-13)
            else
              (-8)
        else
          if place < 20 then
            (-8)
          else
            if place < 21 then
              8
            else
              8
  }

  function FacingX(place: int): int32
    requires 0 <= place < 22
  {
    if place < 11 then
      if place < 5 then
        if place < 2 then
          if place < 1 then
            1
          else
            0
        else
          if place < 3 then
            0
          else
            if place < 4 then
              (-1)
            else
              0
      else
        if place < 8 then
          if place < 6 then
            0
          else
            if place < 7 then
              1
            else
              (-1)
        else
          if place < 9 then
            1
          else
            if place < 10 then
              (-1)
            else
              13
    else
      if place < 16 then
        if place < 13 then
          if place < 12 then
            (-13)
          else
            1
        else
          if place < 14 then
            (-1)
          else
            if place < 15 then
              (-1)
            else
              1
      else
        if place < 19 then
          if place < 17 then
            (-13)
          else
            if place < 18 then
              13
            else
              8
        else
          if place < 20 then
            (-8)
          else
            if place < 21 then
              (-8)
            else
              8
  }

  function FacingY(place: int): int32
    requires 0 <= place < 22
  {
    if place < 11 then
      if place < 5 then
        if place < 2 then
          if place < 1 then
            0
          else
            (-1)
        else
          if place < 3 then
            (-1)
          else
            if place < 4 then
              0
            else
              1
      else
        if place < 8 then
          if place < 6 then
            1
          else
            if place < 7 then
              (-1)
            else
              1
        else
          if place < 9 then
            1
          else
            if place < 10 then
              (-1)
            else
              (-2)
    else
      if place < 16 then
        if place < 13 then
          if place < 12 then
            (-2)
          else
            (-1)
        else
          if place < 14 then
            1
          else
            if place < 15 then
              (-1)
            else
              1
      else
        if place < 19 then
          if place < 17 then
            2
          else
            if place < 18 then
              2
            else
              (-11)
        else
          if place < 20 then
            (-11)
          else
            if place < 21 then
              11
            else
              11
  }

  function Length(place: int): int32
    requires 0 <= place < 22
  {
    if place < 11 then
      if place < 5 then
        if place < 2 then
          if place < 1 then
            194
          else
            200
        else
          if place < 3 then
            205
          else
            if place < 4 then
              194
            else
              205
      else
        if place < 8 then
          if place < 6 then
            200
          else
            if place < 7 then
              20
            else
              20
        else
          if place < 9 then
            20
          else
            if place < 10 then
              20
            else
              173
    else
      if place < 16 then
        if place < 13 then
          if place < 12 then
            173
          else
            20
        else
          if place < 14 then
            20
          else
            if place < 15 then
              20
            else
              20
      else
        if place < 19 then
          if place < 17 then
            173
          else
            if place < 18 then
              173
            else
              185
        else
          if place < 20 then
            185
          else
            if place < 21 then
              185
            else
              185
  }

  function NormalX(place: int): int32
    requires 0 <= place < 22
  {
    if place < 11 then
      if place < 5 then
        if place < 2 then
          if place < 1 then
            65536
          else
            0
        else
          if place < 3 then
            0
          else
            if place < 4 then
              (-65536)
            else
              0
      else
        if place < 8 then
          if place < 6 then
            0
          else
            if place < 7 then
              46345
            else
              (-46345)
        else
          if place < 9 then
            46345
          else
            if place < 10 then
              (-46345)
            else
              64776
    else
      if place < 16 then
        if place < 13 then
          if place < 12 then
            (-64776)
          else
            46345
        else
          if place < 14 then
            (-46345)
          else
            if place < 15 then
              (-46345)
            else
              46345
      else
        if place < 19 then
          if place < 17 then
            (-64776)
          else
            if place < 18 then
              64776
            else
              38557
        else
          if place < 20 then
            (-38557)
          else
            if place < 21 then
              (-38557)
            else
              38557
  }

  function NormalY(place: int): int32
    requires 0 <= place < 22
  {
    if place < 11 then
      if place < 5 then
        if place < 2 then
          if place < 1 then
            0
          else
            (-65536)
        else
          if place < 3 then
            (-65536)
          else
            if place < 4 then
              0
            else
              65536
      else
        if place < 8 then
          if place < 6 then
            65536
          else
            if place < 7 then
              (-46345)
            else
              46345
        else
          if place < 9 then
            46345
          else
            if place < 10 then
              (-46345)
            else
              (-9965)
    else
      if place < 16 then
        if place < 13 then
          if place < 12 then
            (-9965)
          else
            (-46345)
        else
          if place < 14 then
            46345
          else
            if place < 15 then
              (-46345)
            else
              46345
      else
        if place < 19 then
          if place < 17 then
            9965
          else
            if place < 18 then
              9965
            else
              (-53016)
        else
          if place < 20 then
            (-53016)
          else
            if place < 21 then
              53016
            else
              53016
  }

  function Slack(place: int): int32
    requires 0 <= place < 22
  {
    if place < 11 then
      if place < 5 then
        if place < 2 then
          if place < 1 then
            1024
          else
            1024
        else
          if place < 3 then
            1024
          else
            if place < 4 then
              1024
            else
              1024
      else
        if place < 8 then
          if place < 6 then
            1024
          else
            if place < 7 then
              1448
            else
              1448
        else
          if place < 9 then
            1448
          else
            if place < 10 then
              1448
            else
              13469
    else
      if place < 16 then
        if place < 13 then
          if place < 12 then
            13469
          else
            1448
        else
          if place < 14 then
            1448
          else
            if place < 15 then
              1448
            else
              1448
      else
        if place < 19 then
          if place < 17 then
            13469
          else
            if place < 18 then
              13469
            else
              13928
        else
          if place < 20 then
            13928
          else
            if place < 21 then
              13928
            else
              13928
  }

  function Behind(place: int): int32
    requires 0 <= place < 22
  { [8192, 8192, 8192, 8192, 8192, 8192, 8192, 8192, 8192, 8192, 106496, 106496, 8192, 8192, 8192, 8192, 106496, 106496, 65536, 65536, 65536, 65536][place] }

  function TipAt(place: int): int32
    requires 0 <= place < 22
  {
    if place < 11 then
      if place < 5 then
        if place < 2 then
          if place < 1 then
            (-1)
          else
            (-1)
        else
          if place < 3 then
            (-1)
          else
            if place < 4 then
              (-1)
            else
              (-1)
      else
        if place < 8 then
          if place < 6 then
            (-1)
          else
            if place < 7 then
              1
            else
              1
        else
          if place < 9 then
            1
          else
            if place < 10 then
              1
            else
              (-1)
    else
      if place < 16 then
        if place < 13 then
          if place < 12 then
            (-1)
          else
            0
        else
          if place < 14 then
            0
          else
            if place < 15 then
              0
            else
              0
      else
        if place < 19 then
          if place < 17 then
            (-1)
          else
            if place < 18 then
              (-1)
            else
              1
        else
          if place < 20 then
            1
          else
            if place < 21 then
              1
            else
              1
  }

  function PastX(place: int): int32
    requires 0 <= place < 22
  {
    if place < 11 then
      if place < 5 then
        if place < 2 then
          if place < 1 then
            0
          else
            0
        else
          if place < 3 then
            0
          else
            if place < 4 then
              0
            else
              0
      else
        if place < 8 then
          if place < 6 then
            0
          else
            if place < 7 then
              1
            else
              0
        else
          if place < 9 then
            1
          else
            if place < 10 then
              0
            else
              0
    else
      if place < 16 then
        if place < 13 then
          if place < 12 then
            0
          else
            0
        else
          if place < 14 then
            (-1)
          else
            if place < 15 then
              (-1)
            else
              0
      else
        if place < 19 then
          if place < 17 then
            0
          else
            if place < 18 then
              0
            else
              0
        else
          if place < 20 then
            0
          else
            if place < 21 then
              0
            else
              0
  }

  function PastY(place: int): int32
    requires 0 <= place < 22
  {
    if place < 11 then
      if place < 5 then
        if place < 2 then
          if place < 1 then
            0
          else
            0
        else
          if place < 3 then
            0
          else
            if place < 4 then
              0
            else
              0
      else
        if place < 8 then
          if place < 6 then
            0
          else
            if place < 7 then
              0
            else
              1
        else
          if place < 9 then
            0
          else
            if place < 10 then
              (-1)
            else
              0
    else
      if place < 16 then
        if place < 13 then
          if place < 12 then
            0
          else
            (-1)
        else
          if place < 14 then
            0
          else
            if place < 15 then
              0
            else
              1
      else
        if place < 19 then
          if place < 17 then
            0
          else
            if place < 18 then
              0
            else
              (-1)
        else
          if place < 20 then
            (-1)
          else
            if place < 21 then
              1
            else
              1
  }
}

module FrozenFix {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes

  const One: int32 := 65536

  const MaxValue: int32 := 2147483647

  const MinValue: int32 := (-2147483648)

  const MaxRoot: int64 := 2097151

  function Abs(value: int32): (result: int32)
    requires value != MinValue
    ensures result == Size(value)
  {
    (if (value < 0) then Neg32(value) else value)
  }

  function Least(a: int32, b: int32): (result: int32)
  {
    (if (a <= b) then a else b)
  }

  function Most(a: int32, b: int32): (result: int32)
  {
    (if (a >= b) then a else b)
  }

  opaque function Times(a: int32, b: int32): (result: int32)
    requires Fits(a, b)
    ensures Within(result, 0x4000_0000)
    ensures Within(a, One) ==> Within(result, Size(b))
    ensures Within(b, One) ==> Within(result, Size(a))
    ensures Within(a, 2 * One) ==> Within(result, 2 * Size(b))
    ensures Within(b, 2 * One) ==> Within(result, 2 * Size(a))
    ensures Within(a, 4 * One) ==> Within(result, 4 * Size(b))
    ensures (a >= 0 && b >= 0) || (a <= 0 && b <= 0) ==> result >= 0
    ensures (a >= 0 && b <= 0) || (a <= 0 && b >= 0) ==> result <= 0
  {
    TimesBounds(a, b);
    To32((((Mul64((a), b)) / 65536)))
  }

  opaque function Times64(a: int64, b: int64): (result: int64)
    requires Within(a, 0x8000_0000) && Within(b, 0x8000_0000)
    ensures Within(result, 0x4000_0000_0000)
    ensures Within(a, 2 * One) ==> Within(result, 2 * Size(b))
    ensures Within(b, 2 * One) ==> Within(result, 2 * Size(a))
    ensures (a >= 0 && b >= 0) || (a <= 0 && b <= 0) ==> result >= 0
    ensures (a >= 0 && b <= 0) || (a <= 0 && b >= 0) ==> result <= 0
  {
    WideBounds(a, b);
    ((Mul64(a, b)) / 65536)
  }

  opaque function Over(a: int32, b: int32): (result: int32)
    ensures b != 0 && Size(a) <= Size(b) ==> Within(result, One)
    ensures b != 0 && Size(a) <= 2 * Size(b) ==> Within(result, 2 * One)
    ensures b != 0 && Size(a) <= 4 * Size(b) ==> Within(result, 4 * One)
    ensures b > 0 && a >= 0 ==> result >= 0
    ensures b > 0 && a <= 0 ==> result <= 0
  {
    OverBounds(a, b);
    assert b != 0 ==> Within(Cut(a * Unit, b), 0x8000_0000_0000);
    if (b == 0) then
      MaxValue
    else
      var quotient := Div64((Mul64((a), 65536)), b);
      (if (quotient > MaxValue) then MaxValue else (if (quotient < MinValue) then MinValue else To32(quotient)))
  }

  opaque function WholeRoot(value: int64): (result: int64)
    requires 0 <= value <= 0x7fff_ffff * 0x7fff_ffff
    ensures IsRoot(result, value) && result <= 0x7fff_ffff
  {
    RootFrom(value, RootGuess(value))
  }

  function RootFrom_Loop2(value: int64, guess: int64, root: int64): (result: int64)
    requires 0 <= value <= 0x7fff_ffff * 0x7fff_ffff
    requires 0 <= root <= 0x7fff_ffff && root * root <= value
    ensures IsRoot(result, value) && result <= 0x7fff_ffff
    decreases 0x7fff_ffff - root
  {
    RootsBelow(root);
    if ((root < 2147483647) && (Mul64((Add64(root, 1)), (Add64(root, 1))) <= value)) then
      var root := Add64(root, 1);
      RootFrom_Loop2(value, guess, root)
    else
      root
  }

  function RootFrom_Loop1(value: int64, guess: int64, root: int64): (result: int64)
    requires 0 <= value <= 0x7fff_ffff * 0x7fff_ffff
    requires 0 <= root <= 0x7fff_ffff
    ensures IsRoot(result, value) && result <= 0x7fff_ffff
    decreases root
  {
    RootsBelow(root);
    if (Mul64(root, root) > value) then
      var root := Sub64(root, 1);
      RootFrom_Loop1(value, guess, root)
    else
      RootFrom_Loop2(value, guess, root)
  }

  function RootFrom(value: int64, guess: int64): (result: int64)
    requires 0 <= value <= 0x7fff_ffff * 0x7fff_ffff
    ensures IsRoot(result, value) && result <= 0x7fff_ffff
  {
    var root := (if (guess < 0) then 0 else (if (guess > 2147483647) then 2147483647 else guess));
    RootFrom_Loop1(value, guess, root)
  }

  opaque function Root(value: int64): (result: int32)
    ensures 0 <= result <= 0x1fff_ff00
    ensures result == 0 <==> value <= 0
    ensures result % 256 == 0
    ensures 0 <= value < 0x400_0000_0000 ==> IsRoot(result / 256, value)
    ensures value >= 0x3ff_ffc0_0001 ==> result == 0x1fff_ff00
  {
    if (value <= 0) then
      0
    else
      if (value >= 4398042316801) then
        536870656
      else
        var root := WholeRoot(value);
        RootUnder(root, value, MaxRoot);
        To32((Mul64(root, 256)))
  }

  function Whole(value: int32): (result: int32)
  {
    (value / 65536)
  }
}

module FrozenVectors {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import Fix = FrozenFix

  function Bounded(v: Vec): (result: bool)
  {
    ((((v.X >= (-536870912)) && (v.X <= 536870912)) && (v.Y >= (-536870912))) && (v.Y <= 536870912))
  }

  function IsZero(v: Vec): (result: bool)
  {
    ((v.X == 0) && (v.Y == 0))
  }

  function Norm(v: Vec): (result: int64)
    requires Bounded(v)
    ensures 0 <= result <= 0x8000_0000_0000
  {
    Add64(Fix.Times64(v.X, v.X), Fix.Times64(v.Y, v.Y))
  }

  function Length(v: Vec): (result: int32)
    requires Bounded(v)
    ensures 0 <= result <= 0x1fff_ff00
    ensures Size(v.X) <= result + 256 && Size(v.Y) <= result + 256
    ensures result == 0 || result >= 256
    ensures result <= Size(v.X) + Size(v.Y)
  {
    reveal Fix.Times64();
    LengthReaches(v.X, v.Y, Fix.Root(Norm(v)));
    Fix.Root(Norm(v))
  }

  function Dot(v: Vec, w: Vec): (result: int64)
    requires Bounded(v) && Bounded(w)
    ensures Within(result, 0x8000_0000_0000)
  {
    Add64(Fix.Times64(v.X, w.X), Fix.Times64(v.Y, w.Y))
  }

  function Over(v: Vec, length: int32): (result: Vec)
  {
    (if (length == 0) then Vec(0, 0) else Vec(Fix.Over(v.X, length), Fix.Over(v.Y, length)))
  }

  function Direction(v: Vec): (result: Vec)
    requires Bounded(v)
    ensures Within(result.X, 2 * Unit) && Within(result.Y, 2 * Unit)
  {
    Over(v, Length(v))
  }

  function Scale(v: Vec, factor: int32): (result: Vec)
    requires Fits(v.X, factor) && Fits(v.Y, factor)
  {
    Vec(Fix.Times(v.X, factor), Fix.Times(v.Y, factor))
  }

  function Add(v: Vec, w: Vec): (result: Vec)
    requires Bounded(v) && Bounded(w)
  {
    Vec(Add32(v.X, w.X), Add32(v.Y, w.Y))
  }

  function Less(v: Vec, w: Vec): (result: Vec)
    requires Bounded(v) && Bounded(w)
  {
    Vec(Sub32(v.X, w.X), Sub32(v.Y, w.Y))
  }

  function Back(v: Vec): (result: Vec)
    requires Bounded(v)
  {
    Vec(Neg32(v.X), Neg32(v.Y))
  }

  function Shorten(v: Vec, amount: int32): (result: Vec)
    requires Bounded(v) && 0 <= amount
  {
    ShortenFrom(v, Length(v), amount)
  }

  function ShortenFrom(v: Vec, length: int32, amount: int32): (result: Vec)
    requires Bounded(v) && 0 <= length <= 0x1fff_ff00 && 0 <= amount
    requires length == 0 || (Size(v.X) <= 2 * length && Size(v.Y) <= 2 * length) || (length <= 0x80_0000 && Size(v.X) <= 4 * length && Size(v.Y) <= 4 * length)
    ensures length <= 0x80_0000 ==> Within(result.X, 4 * length) && Within(result.Y, 4 * length)
  {
    (if (length <= amount) then Vec(0, 0) else Scale(Over(v, length), Sub32(length, amount)))
  }

  function Along(v: Vec, w: Vec): (result: int32)
    requires Within(v.X, 0x1000_0000) && Within(v.Y, 0x1000_0000) && Bounded(w)
  {
    var direction := Direction(w);
    Add32(Fix.Times(v.X, direction.X), Fix.Times(v.Y, direction.Y))
  }

  function Cosine(v: Vec, w: Vec): (result: int32)
    requires Bounded(v) && Bounded(w)
    ensures Within(result, 8 * Unit)
  {
    var a := Direction(v);
    var b := Direction(w);
    Add32(Fix.Times(a.X, b.X), Fix.Times(a.Y, b.Y))
  }

  function SameDirection(v: Vec, w: Vec): (result: bool)
    requires Bounded(v) && Bounded(w)
  {
    (Fix.Abs(Sub32(65536, Cosine(v, w))) < 1000)
  }

  function OppositeDirection(v: Vec, w: Vec): (result: bool)
    requires Bounded(v) && Bounded(w)
  {
    (Fix.Abs(Add32(65536, Cosine(v, w))) < 1000)
  }
}

module FrozenAngles {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import AngleTables = FrozenAngleTables
  import Fix = FrozenFix

  const Pi: int32 := 205887

  const HalfPi: int32 := 102944

  const UnitsPerPi: int32 := 8388608

  const QuarterTurn: int32 := 4194304

  function Cos(angle: int32): (result: int32)
    requires Within(angle, 8 * Pi)
    ensures Within(result, Unit)
  {
    AngleTables.Cosines(TableIndex(Add32(ToUnits(angle), 16384)))
  }

  function Sin(angle: int32): (result: int32)
    requires Within(angle, 8 * Pi)
    ensures Within(result, Unit)
  {
    AngleTables.Cosines(TableIndex(Add32(Sub32(ToUnits(angle), QuarterTurn), 16384)))
  }

  function TableIndex(units: int32): (result: int32)
    ensures 0 <= result < 512
  {
    var place := Rem32(((units / 32768)), 512);
    (if (place < 0) then Add32(place, 512) else place)
  }

  function ToUnits(angle: int32): (result: int32)
    requires Within(angle, 8 * Pi)
    ensures Within(result, 0x3000_0000)
    ensures Within(angle, HalfPi + 1) ==> Within(result, 0x40_0100)
  {
    reveal Fix.Times(), Fix.Over();
    ScaledWithin(angle, UnitsPerPi, Pi, HalfPi + 1, 0x40_0100);
    Fix.Over(Fix.Times(angle, UnitsPerPi), Pi)
  }

  function FromUnits(units: int32): (result: int32)
    requires Within(units, 0x100_0000)
    ensures Within(result, 2 * Pi)
    ensures Within(units, QuarterTurn) ==> Within(result, HalfPi + 1)
  {
    reveal Fix.Times(), Fix.Over();
    CutThenTimesWithin(units, UnitsPerPi, Pi, 0x100_0000, 2 * Unit, 2 * Pi);
    CutThenTimesWithin(units, UnitsPerPi, Pi, QuarterTurn, Unit / 2, HalfPi);
    Fix.Times(Fix.Over(units, UnitsPerPi), Pi)
  }

  function Of(y: int32, x: int32): (result: int32)
    requires Within(x, 0x4000_0000) && Within(y, 0x4000_0000)
    ensures Within(result, 2 * Pi)
  {
    if (x == 0) then
      (if (y == 0) then 0 else FromUnits((if (y > 0) then QuarterTurn else (-4194304))))
    else
      var slope := ToUnits(OfSlope(Fix.Over(y, x)));
      var angle := (if ((((slope > 0) && (y < 0))) || (((slope < 0) && (y > 0)))) then Neg32(slope) else slope);
      if (x > 0) then
        FromUnits(angle)
      else
        var turned := FromUnits((if (y >= 0) then Add32(angle, UnitsPerPi) else Sub32(angle, UnitsPerPi)));
        (if (turned >= 0) then Sub32(411774, turned) else Sub32((-411774), turned))
  }

  function OfSlope_Loop1(slope: int32, low: int32, high: int32, middle: int32): (result: int32)
    requires 0 <= low <= middle <= high <= 255 && middle == (low + high) / 2
    requires if slope >= 0 then high <= 127 else low >= 128
    ensures Within(result, HalfPi + 1)
    decreases high - low
  {
    if ((((slope > AngleTables.Tangents(middle)) && (middle < high))) || (((slope < AngleTables.Tangents(middle)) && (middle > low)))) then
      var (low, high) :=
        if (slope > AngleTables.Tangents(middle)) then
          var low := Add32(middle, 1);
          (low, high)
        else
          var high := Sub32(middle, 1);
          (low, high);
      var middle := Div32((Add32(low, high)), 2);
      OfSlope_Loop1(slope, low, high, middle)
    else
      FromUnits((if (slope >= 0) then Mul32(middle, 32768) else Sub32((Mul32(middle, 32768)), UnitsPerPi)))
  }

  function OfSlope(slope: int32): (result: int32)
    ensures Within(result, HalfPi + 1)
  {
    var low := (if (slope >= 0) then 0 else 128);
    var high := (if (slope >= 0) then 127 else 255);
    var middle := Div32((Add32(low, high)), 2);
    OfSlope_Loop1(slope, low, high, middle)
  }

  function Between(v: Vec, w: Vec): (result: int32)
    requires Within(v.X, 0x4000_0000) && Within(v.Y, 0x4000_0000) && Within(w.X, 0x4000_0000) && Within(w.Y, 0x4000_0000)
    ensures Within(result, 2 * Pi)
  {
    var difference := Sub32(Of(w.Y, w.X), Of(v.Y, v.X));
    (if (difference > Pi) then Sub32(difference, 411774) else (if (difference < (-205887)) then Add32(411774, difference) else difference))
  }

  function Turned(v: Vec, angle: int32): (result: Vec)
    requires Within(v.X, 0x1000_0000) && Within(v.Y, 0x1000_0000) && Within(angle, 8 * Pi)
    ensures Within(result.X, Size(v.X) + Size(v.Y)) && Within(result.Y, Size(v.X) + Size(v.Y))
  {
    var cos := Cos(angle);
    var sin := Sin(angle);
    Vec(Sub32(Fix.Times(v.X, cos), Fix.Times(v.Y, sin)), Add32(Fix.Times(v.X, sin), Fix.Times(v.Y, cos)))
  }
}

module FrozenFriction {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import Fix = FrozenFix
  import Vectors = FrozenVectors

  const FastestVelocity: int32 := 4194304

  const FastestRoll: int32 := 8388608

  const MostSpin: int32 := 8388608

  const Linear: int32 := 19258

  const Reduced: int32 := 7703

  const Rotation: int32 := 806

  const Side: int32 := 1964

  const SpinTransfer: int32 := 19660

  const LongestSlide: int32 := 4096

  function SoundVelocity(velocity: Vec): (result: bool)
  {
    ((((velocity.X >= (-4194304)) && (velocity.X <= FastestVelocity)) && (velocity.Y >= (-4194304))) && (velocity.Y <= FastestVelocity))
  }

  function Sound(ball: Motion): (result: bool)
  {
    ((((((SoundVelocity(ball.Velocity) && (ball.Roll.X >= (-8388608))) && (ball.Roll.X <= FastestRoll)) && (ball.Roll.Y >= (-8388608))) && (ball.Roll.Y <= FastestRoll)) && (ball.Spin >= (-8388608))) && (ball.Spin <= MostSpin))
  }

  function SoundSlide(slide: Slide): (result: bool)
  {
    ((((slide.Ticks >= 0) && (slide.Ticks <= LongestSlide)) && (slide.NextMark >= 1)) && (slide.NextMark <= 8192))
  }

  function IsGoing(ball: Motion): (result: bool)
    requires Sound(ball)
  {
    ((!(Vectors.IsZero(ball.Velocity)) || (Vectors.Length(ball.Roll) > 0)) || (ball.Spin != 0))
  }

  function Keep(value: int32, most: int32): (result: int32)
    requires 0 <= most
    ensures Within(result, most)
    ensures Within(value, most) ==> result == value
  {
    (if (value > most) then most else (if (value < Neg32(most)) then Neg32(most) else value))
  }

  function KeptVelocity(velocity: Vec): (result: Vec)
  {
    Vec(Keep(velocity.X, FastestVelocity), Keep(velocity.Y, FastestVelocity))
  }

  function Kept(velocity: Vec, roll: Vec, spin: int32, sliding: bool): (result: Motion)
    ensures Sound(result)
  {
    Motion(KeptVelocity(velocity), Vec(Keep(roll.X, FastestRoll), Keep(roll.Y, FastestRoll)), Keep(spin, MostSpin), sliding)
  }

  function LessSpin(spin: int32, amount: int32): (result: int32)
    requires Within(spin, MostSpin) && 0 <= amount
    ensures Size(result) <= Size(spin)
  {
    (if (spin >= 0) then ((if (spin <= amount) then 0 else Sub32(spin, amount))) else ((if (Neg32(spin) <= amount) then 0 else Add32(spin, amount))))
  }

  function Tick(ball: Motion, slide: Slide): (result: (Motion, Slide))
    requires Sound(ball) && SoundSlide(slide)
    ensures Sound(result.0) && SoundSlide(result.1)
  {
    var spin := LessSpin(ball.Spin, Side);
    if !(IsGoing(ball)) then
      (ball.(Spin := spin), slide.(Ticks := 0, NextMark := 1))
    else
      if !(ball.Sliding) then
        var slower := Vectors.Shorten(ball.Velocity, Rotation);
        (Kept(slower, slower, spin, false), slide.(Ticks := 0, NextMark := 1))
      else
        var next := SlideStep(ball.Velocity, ball.Roll, spin);
        var goneOn := ((ball.Velocity == slide.LastVelocity) && (ball.Roll == slide.LastRoll));
        var ticks := (if goneOn then slide.Ticks else 0);
        var nextMark := (if goneOn then slide.NextMark else 1);
        if !(next.Sliding) then
          (next, slide.(Ticks := ticks, NextMark := nextMark))
        else
          if (((ticks > 0) && (next.Velocity == slide.MarkVelocity)) && (next.Roll == slide.MarkRoll)) then
            var round := (!(Vectors.IsZero(next.Velocity)) || !(Vectors.IsZero(next.Roll)));
            ((if round then next.(Roll := next.Velocity, Sliding := false) else next), Slide(ticks, nextMark, next.Velocity, next.Roll, slide.MarkVelocity, slide.MarkRoll))
          else
            if (ticks >= LongestSlide) then
              (next.(Roll := next.Velocity, Sliding := false), slide.(Ticks := 0, NextMark := 1))
            else
              var ticks := Add32(ticks, 1);
              (if ((ticks == nextMark) && (nextMark <= LongestSlide)) then (next, Slide(ticks, Mul32(nextMark, 2), next.Velocity, next.Roll, next.Velocity, next.Roll)) else (next, Slide(ticks, nextMark, next.Velocity, next.Roll, slide.MarkVelocity, slide.MarkRoll)))
  }

  function SlideStep(velocity: Vec, roll: Vec, spin: int32): (result: Motion)
    requires Sound(Motion(velocity, roll, spin, true))
    ensures Sound(result)
  {
    var opposite := Vectors.OppositeDirection(velocity, roll);
    var rollSpeed := Vectors.Length(roll);
    if ((Vectors.SameDirection(velocity, roll) || opposite) || (rollSpeed == 0)) then
      var (along, rollAlong) := (if opposite then (Vectors.Shorten(velocity, Reduced), Vectors.Shorten(roll, Linear)) else SlideAlong(velocity, roll, Sub32(rollSpeed, Vectors.Length(velocity))));
      Kept(along, rollAlong, spin, (((along.X / 256) != (rollAlong.X / 256)) || ((along.Y / 256) != (rollAlong.Y / 256))))
    else
      var given := Traded(velocity);
      var taken := Traded(roll);
      var step := Vectors.Less(taken, given);
      if (Mul64(4, Vectors.Norm(step)) >= Vectors.Norm(Vectors.Less(velocity, roll))) then
        var middle := Vectors.Scale(Vectors.Add(velocity, roll), 32768);
        Kept(middle, middle, spin, false)
      else
        var turned := Vectors.Less(roll, step);
        (if Vectors.SameDirection(turned, velocity) then Kept(velocity, Vectors.Scale(Vectors.Direction(velocity), Vectors.Length(turned)), spin, true) else Kept(Vectors.Add(velocity, step), turned, spin, true))
  }

  function SlideAlong(velocity: Vec, roll: Vec, excess: int32): (result: (Vec, Vec))
    requires Sound(Motion(velocity, roll, 0, true)) && Within(excess, 0x1fff_ff00)
    ensures Vectors.Bounded(result.0) && Vectors.Bounded(result.1)
  {
    if ((excess < 0) && (Neg32(excess) <= 26961)) then
      var both := Vectors.Shorten(velocity, Linear);
      (both, both)
    else
      if (excess < 0) then
        var slower := Vectors.Shorten(velocity, Reduced);
        (slower, Lengthened((if Vectors.IsZero(roll) then Vectors.Direction(slower) else roll), Linear))
      else
        if (excess <= 26961) then
          var both := Vectors.Shorten(velocity, Reduced);
          (both, both)
        else
          (Lengthened(velocity, Reduced), Vectors.Shorten(roll, Linear))
  }

  function Lengthened(v: Vec, amount: int32): (result: Vec)
    requires Within(v.X, FastestRoll) && Within(v.Y, FastestRoll) && 0 <= amount <= Unit
    ensures Within(result.X, FastestRoll + 2 * Unit) && Within(result.Y, FastestRoll + 2 * Unit)
  {
    Vectors.Add(v, Vectors.Scale(Vectors.Direction(v), amount))
  }

  function Traded(v: Vec): (result: Vec)
    requires Within(v.X, FastestRoll) && Within(v.Y, FastestRoll)
    ensures Within(result.X, 2 * FastestRoll) && Within(result.Y, 2 * FastestRoll)
  {
    var length := Vectors.Length(v);
    var part := (if ((length == 0) || (SpinTransfer < Fix.Over(65536, length))) then Vectors.Over(v, length) else Vectors.Scale(v, SpinTransfer));
    Vectors.Scale(part, Linear)
  }
}

module FrozenBounces {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import Angles = FrozenAngles
  import Fix = FrozenFix
  import Friction = FrozenFriction
  import Vectors = FrozenVectors

  const KeptByBall: int32 := 55536

  const Half: int32 := 32768

  const Tenth: int32 := 6553

  const Quarter: int32 := 16384

  const RollLoss: int32 := 393216

  const SpinGiven: int32 := 524288

  const BoostX: int32 := 28246016

  const BoostY: int32 := 11272192

  const EighthTurn: int32 := 46464

  function BoostFor(velocity: Vec): (result: int32)
    requires Within(velocity.X, Friction.FastestVelocity) && Within(velocity.Y, Friction.FastestVelocity)
    ensures 0 <= result <= 3 * Unit
  {
    var speed := Fix.Whole(Vectors.Length(velocity));
    (if (speed > 5) then Add32(65536, Mul32((Sub32(speed, 5)), 579)) else 65536)
  }

  function OffBall(ball: Motion, toOther: Vec, otherVelocity: Vec, boosted: bool, factor: int32): (result: Motion)
    requires Friction.Sound(ball) && Within(otherVelocity.X, Friction.FastestVelocity) && Within(otherVelocity.Y, Friction.FastestVelocity)
    requires Vectors.Bounded(toOther) && 0 <= factor <= 3 * Unit
    ensures Friction.Sound(result)
  {
    var direction := Vectors.Direction(toOther);
    var push := Vectors.Scale(direction, To32((Sub64(Vectors.Dot(ball.Velocity, direction), Vectors.Dot(otherVelocity, direction)))));
    var velocity := Friction.KeptVelocity(Vectors.Less(ball.Velocity, push));
    var velocity :=
      if (boosted && (((Vectors.Norm(ball.Velocity) < 5) || (Vectors.Cosine(ball.Velocity, velocity) <= EighthTurn)))) then
        var velocity := Friction.KeptVelocity(Vectors.Scale(velocity, (if (Vectors.Norm(velocity) >= 65536) then factor else Mul32(factor, SlowPart(velocity)))));
        velocity
      else
        velocity;
    var impulse := Fix.Abs(Vectors.Along(velocity, push));
    var normal := Vectors.Direction(Vectors.Direction(push));
    var rollLoss := Vectors.Along(Vectors.Scale(normal, Fix.Times(impulse, Half)), ball.Roll);
    var roll := (if (rollLoss > 0) then Vectors.Shorten(ball.Roll, rollLoss) else ball.Roll);
    var spin := Friction.LessSpin(ball.Spin, Fix.Times(Tenth, impulse));
    var velocity := Vectors.Scale(velocity, KeptByBall);
    (if (Vectors.Norm(velocity) < 5) then Friction.Kept(Vec(0, 0), Vec(0, 0), spin, ball.Sliding) else Friction.Kept(velocity, roll, spin, ball.Sliding))
  }

  function Pair(a: Motion, b: Motion, apart: Vec, boostA: bool, boostB: bool, factor: int32): (result: (Motion, Motion))
    requires Friction.Sound(a) && Friction.Sound(b) && Within(apart.X, 0x200_0000) && Within(apart.Y, 0x200_0000) && !Vectors.IsZero(apart)
    requires 0 <= factor <= 3 * Unit
    ensures Friction.Sound(result.0) && Friction.Sound(result.1)
    ensures !boostA && !boostB ==> Going(Vectors.Less(result.0.Velocity, result.1.Velocity), apart) <= 0
  {
    var offA := OffBall(a, apart, b.Velocity, boostA, factor);
    var offB := OffBall(b, Vectors.Back(apart), a.Velocity, boostB, factor);
    if (boostA || boostB) then
      (offA, offB)
    else
      var (velocityA, velocityB) := Parted(offA.Velocity, offB.Velocity, apart);
      (offA.(Velocity := velocityA), offB.(Velocity := velocityB))
  }

  function Parted(a: Vec, b: Vec, apart: Vec): (result: (Vec, Vec))
    requires Friction.SoundVelocity(a) && Friction.SoundVelocity(b) && Within(apart.X, 0x200_0000) && Within(apart.Y, 0x200_0000) && !Vectors.IsZero(apart)
    ensures Friction.SoundVelocity(result.0) && Friction.SoundVelocity(result.1)
    ensures Going(Vectors.Less(result.0, result.1), apart) <= 0
    ensures Going(Vectors.Less(a, b), apart) <= 0 ==> result == (a, b)
  {
    var closing := Going(Vectors.Less(a, b), apart);
    if (closing <= 0) then
      (a, b)
    else
      Difference(a.X, b.X, apart.X);
      Difference(a.Y, b.Y, apart.Y);
      assert Going(Vectors.Less(Vec(0, 0), Vec(0, 0)), apart) == 0;
      if Vectors.IsZero(a) then
        var held := Held(b, Vectors.Back(apart), closing);
        Difference(a.X, held.X, apart.X);
        Difference(a.Y, held.Y, apart.Y);
        (if Friction.SoundVelocity(held) then (a, held) else (a, a))
      else
        var slowed := Held(a, apart, closing);
        Difference(slowed.X, b.X, apart.X);
        Difference(slowed.Y, b.Y, apart.Y);
        (if Friction.SoundVelocity(slowed) then (slowed, b) else (Vec(0, 0), Vec(0, 0)))
  }

  function SlowPart(velocity: Vec): (result: int32)
    requires Within(velocity.X, Friction.FastestVelocity) && Within(velocity.Y, Friction.FastestVelocity)
    ensures 0 <= result <= 5
  {
    var fifths := Fix.Whole(Mul32(Vectors.Length(velocity), 5));
    (if (fifths >= 5) then 0 else Sub32(5, fifths))
  }

  function InBoost(number: int32, place: Vec): (result: bool)
    requires Within(place.X, 0x1000_0000) && Within(place.Y, 0x1000_0000)
  {
    ((number < 11) && (Vectors.Length(Vectors.Less(Vec(BoostX, BoostY), place)) < 2621440))
  }

  function OffCushion(ball: Motion, normal: Vec, facing: Vec): (result: Motion)
    requires Friction.Sound(ball) && Within(normal.X, Unit) && Within(normal.Y, Unit) && Within(facing.X, Unit) && Within(facing.Y, Unit) && !Vectors.IsZero(facing)
    ensures Friction.Sound(result)
    ensures Going(result.Velocity, facing) >= 0
  {
    var speed := Fix.Abs(Add32(Fix.Times(ball.Velocity.X, normal.X), Fix.Times(ball.Velocity.Y, normal.Y)));
    reveal Fix.Times();
    TimesWithin(speed, RollLoss, 0x80_0000, RollLoss, 0x300_0000);
    var rollLoss := (if Vectors.IsZero(ball.Roll) then 0 else Fix.Abs(Vectors.Along(Vectors.Scale(normal, Fix.Times(speed, RollLoss)), ball.Roll)));
    var given := Friction.Keep(ball.Spin, Fix.Times(SpinGiven, speed));
    var turned := TurnedBack(ball.Velocity, normal, Fix.Times(speed, Quarter));
    var spun := (if (given == 0) then turned else Vectors.Add(turned, Vectors.Scale(AlongCushion(normal), given)));
    var velocity := NotInto(Friction.KeptVelocity(Reversed(spun, normal)), facing);
    Friction.Kept(velocity, (if (rollLoss > 0) then Vectors.Shorten(ball.Roll, rollLoss) else ball.Roll), Sub32(ball.Spin, given), true)
  }

  function TurnedBack(velocity: Vec, normal: Vec, loss: int32): (result: Vec)
    requires Within(velocity.X, Friction.FastestVelocity) && Within(velocity.Y, Friction.FastestVelocity)
    requires Within(normal.X, Unit) && Within(normal.Y, Unit) && 0 <= loss
    ensures Within(result.X, 0x200_0000) && Within(result.Y, 0x200_0000)
  {
    var length := Vectors.Length(velocity);
    (if (length == 0) then Vec(0, 0) else Vectors.ShortenFrom(Vectors.Back(Angles.Turned(velocity, Mul32(2, Angles.Between(velocity, normal)))), length, loss))
  }

  function AlongCushion(normal: Vec): (result: Vec)
    requires Within(normal.X, Unit) && Within(normal.Y, Unit)
    ensures Within(result.X, 2 * Unit) && Within(result.Y, 2 * Unit)
  {
    Vectors.Direction(Angles.Turned(normal, (-102944)))
  }

  function Reversed(velocity: Vec, normal: Vec): (result: Vec)
    requires Within(velocity.X, 0x400_0000) && Within(velocity.Y, 0x400_0000) && Within(normal.X, Unit) && Within(normal.Y, Unit)
  {
    var into := Neg64(Vectors.Dot(velocity, normal));
    (if (into > 0) then Vectors.Add(velocity, Vectors.Scale(normal, Mul32(2, To32(into)))) else velocity)
  }

  function NotInto(velocity: Vec, facing: Vec): (result: Vec)
    requires Friction.SoundVelocity(velocity) && Within(facing.X, Unit) && Within(facing.Y, Unit) && !Vectors.IsZero(facing)
    ensures Friction.SoundVelocity(result) && Going(result, facing) >= 0
    ensures Going(velocity, facing) >= 0 ==> result == velocity
  {
    var along := Going(velocity, facing);
    if (along >= 0) then
      velocity
    else
      Difference(0, velocity.X, facing.X);
      Difference(0, velocity.Y, facing.Y);
      var held := Held(velocity, Vectors.Back(facing), Neg64(along));
      Difference(0, held.X, facing.X);
      Difference(0, held.Y, facing.Y);
      assert Going(held, facing) >= 0;
      assert Going(Vec(0, 0), facing) == 0;
      Safe(held)
  }

  opaque function Going(v: Vec, w: Vec): (result: int64)
    requires Within(v.X, 0x100_0000) && Within(v.Y, 0x100_0000) && Within(w.X, 0x200_0000) && Within(w.Y, 0x200_0000)
    ensures result == v.X * w.X + v.Y * w.Y
    ensures Within(v.X, 0x80_0000) && Within(v.Y, 0x80_0000) ==> Within(result, 0x80_0000 * Span(w))
  {
    Capped(v.X, w.X, 0x80_0000);
    Capped(v.Y, w.Y, 0x80_0000);
    Capped(v.X, w.X, 0x100_0000);
    Capped(v.Y, w.Y, 0x100_0000);
    Add64(Mul64((v.X), w.X), Mul64((v.Y), w.Y))
  }

  function Span(v: Vec): (result: int32)
    requires Within(v.X, 0x200_0000) && Within(v.Y, 0x200_0000)
    ensures result == Size(v.X) + Size(v.Y)
  {
    Add32(Fix.Abs(v.X), Fix.Abs(v.Y))
  }

  function Held(velocity: Vec, way: Vec, excess: int64): (result: Vec)
    requires Friction.SoundVelocity(velocity) && Within(way.X, 0x200_0000) && Within(way.Y, 0x200_0000) && Span(way) > 0
    requires 0 < excess <= 0x80_0000 * Span(way)
    ensures Within(result.X, 0x100_0000) && Within(result.Y, 0x100_0000)
    ensures velocity.X * way.X + velocity.Y * way.Y - excess >= result.X * way.X + result.Y * way.Y
  {
    HairsAreEnough(excess, Span(way), 0x80_0000);
    HeldBack(velocity.X, way.X, (excess + Span(way) - 1) / Span(way));
    HeldBack(velocity.Y, way.Y, (excess + Span(way) - 1) / Span(way));
    Spread((excess + Span(way) - 1) / Span(way), Size(way.X), Size(way.Y));
    var hairs := To32((Div64((Sub64(Add64(excess, Span(way)), 1)), Span(way))));
    Vec(Sub32(velocity.X, Mul32(hairs, Way(way.X))), Sub32(velocity.Y, Mul32(hairs, Way(way.Y))))
  }

  function Safe(velocity: Vec): (result: Vec)
    ensures Friction.SoundVelocity(result) && (result == velocity || result == Vec(0, 0))
  {
    (if Friction.SoundVelocity(velocity) then velocity else Vec(0, 0))
  }

  function Way(value: int32): (result: int32)
  {
    (if (value > 0) then 1 else (if (value < 0) then (-1) else 0))
  }
}

module FrozenStrike {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import Fix = FrozenFix
  import Friction = FrozenFriction
  import Vectors = FrozenVectors

  const Radius: int32 := 655360

  const LongestPull: int32 := 11534336

  const Force: int64 := 30

  const Thousandth: int64 := 65

  const Stick: int32 := 10289

  const StickByRadius: int32 := 102890

  const SpinForce: int64 := 163840

  const FullPower: int32 := 7864320

  const BreakStretch: int32 := 91750

  function IsLegal(tip: Vec, offset: Vec): (result: bool)
    ensures result ==> Vectors.Bounded(tip) && Vectors.Bounded(offset)
  {
    (((Vectors.Bounded(tip) && Vectors.Bounded(offset)) && (Vectors.Length(tip) <= 12189696)) && (Vectors.Length(offset) < Radius))
  }

  function Struck(tip: Vec, offset: Vec): (result: Motion)
    requires IsLegal(tip, offset)
    ensures Friction.Sound(result)
  {
    var power := Sub32(Vectors.Length(tip), Radius);
    if (power <= 0) then
      Motion(Vec(0, 0), Vec(0, 0), 0, false)
    else
      var away := Vectors.Length(offset);
      var part := Fix.Over(away, Radius);
      var velocity := Vectors.Scale(Vectors.Direction(Vectors.Back(tip)), Speed(power, part));
      (if (away == 0) then Friction.Kept(velocity, Vec(0, 0), 0, true) else Spun(velocity, offset, Spin(power, part)))
  }

  function Spun(velocity: Vec, offset: Vec, size: int32): (result: Motion)
    requires Within(velocity.X, 72 * Unit) && Within(velocity.Y, 72 * Unit) && Vectors.Bounded(offset) && 0 <= size <= 9 * Unit
    ensures Friction.Sound(result)
  {
    var spin := Vectors.Scale(Vectors.Direction(Vec(offset.X, Neg32(offset.Y))), size);
    Friction.Kept(velocity, Vectors.Scale(Vectors.Direction(velocity), Rolled(spin.Y)), Fix.Times(spin.X, 131072), true)
  }

  function Rolled(spin: int32): (result: int32)
    requires Within(spin, 18 * Unit)
    ensures Within(result, 181 * Unit)
  {
    reveal Fix.Times();
    ProductWithin(spin, Radius, 18 * Unit, 10 * Unit);
    Fix.Times(spin, Radius)
  }

  function Speed(power: int32, part: int32): (result: int32)
    requires 0 < power <= LongestPull && 0 <= part <= Unit
    ensures 0 <= result <= 36 * Unit
  {
    var speed := Quotient(To32((((Mul64(Mul64(power, Force), Thousandth)) / 65536))), Stick);
    (if (part == 0) then speed else Fix.Times(speed, Share(part)))
  }

  function Share(part: int32): (result: int32)
    requires 0 <= part <= Unit
    ensures 0 <= result <= Unit
  {
    reveal Fix.Times();
    ProductWithin(part, part, Unit, Unit);
    RootUnder(Fix.Root(Unit - Fix.Times(part, part)) / 256, Unit - Fix.Times(part, part), 257);
    Fix.Root(Sub32(65536, Fix.Times(part, part)))
  }

  function Spin(power: int32, part: int32): (result: int32)
    requires 0 < power <= LongestPull && 0 <= part <= Unit
    ensures 0 <= result <= 9 * Unit
  {
    var turn := To32((((Mul64(Thousandth, To32((((Mul64(part, SpinForce)) / 65536))))) / 65536)));
    ProductWithin(power, turn, LongestPull, 162);
    Quotient(Mul32(To32((((Mul64((power), turn)) / 65536))), 30), StickByRadius)
  }

  function Quotient(a: int32, b: int32): (result: int32)
    requires 0 <= a <= 0x100_0000 && 10289 <= b <= 102890
    ensures result * b <= a * Unit < result * b + b
  {
    CutBounds(a * Unit, b);
    CutWithin(a * Unit, b, 0x700_0000);
    To32((Div64(Mul64(a, 65536), b)))
  }
}

module FrozenTable {
  import opened CSharp
  const PocketsCount: int32 := 6
  const PocketsNone: int32 := (-1)
  const PocketsCaptureSquared: int64 := 841813590016
  const TableAreaLeft: int32 := 2949120
  const TableAreaTop: int32 := 2949120
  const TableAreaRight: int32 := 32964608
  const TableAreaBottom: int32 := 16580608
  const TableAreaSlack: int32 := 8192
  const TableCount: int32 := 16
  const TableInPlay: int32 := (-1)
  const TableAbsent: int32 := 6
  const TableMostContacts: int32 := 256
  const TableClosestSquared: int64 := 1570951397376
  const TableLogSize: int32 := 272
  const ContactsNever: int32 := 131072
  const ContactsNow: int32 := 1
  const ContactsFastestClosing: int32 := 8388608
  const ContactsTouchingSquared: int64 := 26214400
  const ContactsNear: int32 := 1638400
  const SettlingPasses: int32 := 16
  const SettlingWidth: int32 := 1310720
  const SettlingMargin: int32 := 256
  const WholeShotMostTicks: int32 := 4096
  const PlacingWidth: int32 := 1310720
  const PlacingStep: int32 := 327680
  const PlacingFirst: int32 := 3014656
  const PlacingEnd: int32 := 14221312
  const PlacingAcross: int32 := 29818880
  const PlacingMostPlaces: int32 := 1024
  const PlacingBreakLine: int32 := 10092544
  function CentreX(place: int): int32
    requires 0 <= place < 6
  {
    if place < 3 then
      if place < 1 then
        33
      else
        if place < 2 then
          272
        else
          515
    else
      if place < 4 then
        515
      else
        if place < 5 then
          272
        else
          33
  }
  function CentreY(place: int): int32
    requires 0 <= place < 6
  {
    if place < 3 then
      if place < 1 then
        33
      else
        if place < 2 then
          20
        else
          33
    else
      if place < 4 then
        265
      else
        if place < 5 then
          278
        else
          265
  }
}

// When the break's extra power acts: from the first contact of the shot, for a ball with a number under 11 within 40 px of its place.
module FrozenMeeting {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import Bounces = FrozenBounces
  import Friction = FrozenFriction
  import Vectors = FrozenVectors

  predicate Fine(motion: Motion, place: Vec) { Friction.Sound(motion) && 0x12_0000 <= place.X <= 0x212_0000 && 0x12_0000 <= place.Y <= 0x212_0000 }

  function Power(other: Ball, ball: Ball, boost: Boost): Boost requires Fine(other.Motion, other.Place) && Fine(ball.Motion, ball.Place)
  {
    if boost.On && boost.Pending then boost.(Pending := false, Factor := Bounces.BoostFor(if other.Motion.Velocity.X == 0 && other.Motion.Velocity.Y == 0 then ball.Motion.Velocity else other.Motion.Velocity)) else boost
  }

  function Meet(other: Ball, otherNumber: int32, ball: Ball, number: int32, boost: Boost): (Motion, Motion)
    requires Fine(other.Motion, other.Place) && Fine(ball.Motion, ball.Place) && ball.Place != other.Place && 0 <= boost.Factor <= 3 * Unit
  {
    Bounces.Pair(other.Motion, ball.Motion, Vec(ball.Place.X - other.Place.X, ball.Place.Y - other.Place.Y), boost.On && Bounces.InBoost(otherNumber, other.Place), boost.On && Bounces.InBoost(number, ball.Place), boost.Factor)
  }
}

// When a shot gets the break's extra power, and how much longer its pull is made (PoolGame.IsOpeningBreakShot, and the client's
// BuildOpeningBreakCueTip): more than 5 balls but the one struck are where they were racked, and the ball the strike names, not
// the cue ball, is one of them and has at least 2 others of them within 26 px of it, the cue ball not counted.
module FrozenBoost {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import FrozenVectors
  import Fix = FrozenFix

  predicate AtItsStart(ball: Ball, racked: Ball) { ball.Pocket == -1 && ball.Place.X == racked.Place.X && ball.Place.Y == racked.Place.Y }
  predicate IsNear(a: Vec, b: Vec) { var x, y := a.X - b.X, a.Y - b.Y; In32(x) && In32(y) && FrozenVectors.Bounded(Vec(x, y)) && FrozenVectors.Length(Vec(x, y)) <= 26 * Unit }

  function StillThere(balls: Balls, racked: Balls, struck: int, from: int): set<int> requires 0 <= from { set i | from <= i < 16 && i != struck && AtItsStart(balls[i], racked[i]) }
  function Around(balls: Balls, racked: Balls, ball: int, from: int): set<int> requires 0 <= ball < 16 && 0 <= from { set i | from <= i < 16 && i != ball && AtItsStart(balls[i], racked[i]) && IsNear(balls[i].Place, balls[ball].Place) }

  predicate IsOpeningBreakShot(balls: Balls, racked: Balls, struck: int, hint: int)
  {
    |StillThere(balls, racked, struck, 0)| > 5 && 0 < hint < 16 && AtItsStart(balls[hint], racked[hint]) && |Around(balls, racked, hint, 1)| >= 2
  }

  // 1.4 times as far from the ball's centre, as 16.16 has it.
  function Pulled(tip: Vec): Vec requires Fits(tip.X, 91750) && Fits(tip.Y, 91750) { Vec(Fix.Times(tip.X, 91750), Fix.Times(tip.Y, 91750)) }
}

// The length of a tick, and the controls' limits, as the game has them at commit cd52534. They are written here from its own files,
// named beside each. Distances are in 16.16 pixels, times in milliseconds.
module FrozenControls {
  const TickTime := 15 // PoolTableClient.EngineStepMilliseconds; the server's table calls PoolEngine.HandleTimer(15) too
  const LongestPull := 120 * 65536 // CueSprite's constructor: maxPower 120
  const CueLength := 150 * 65536 // CueSprite._length
  const TipGap := 10 * 65536 // CueSprite._tipGap
  const KeyPull := 2 * 65536 // CueSprite.DoChangePower: 2 px a press
  const RepeatAfter := 220 // CueSprite.DirectionRepeatStartMilliseconds
  const MarkReach := 23 * 3 / 5 // English._reach, from its radius of 23: 13 px
  const MarkSquared := MarkReach * MarkReach // halved before it is sent: a quarter of this
  const TapDistance := 8 * 65536 // TouchCueGestures.TapDistance
  const DecideDistance := 6 * 65536 // TouchCueGestures.DecideDistance
  const SteadyDistance := 14 * 65536 // TouchCueGestures.SteadyDistance
  const LeastPull := 4 * 65536 // TouchCueGestures.MinimumPull
  const BreakLine := 154 * 65536 // PoolLayout.AimBallInitPoint
  const FastestStep := 140 * 20 * 268435456 / 1000 // CueControlEditor.RowMax: 140 units of 0.00025 radians, 20 times over with Shift
  const BreakStretch := 91750 // PoolGame.BreakBoost, 1.4f
  const FullPower := 120 * 65536 // PoolGame.FullPower
  const BreakSpread := 10 * 65536 // PoolGame.BreakPowerSpread
  const NextTo := 26 * 65536 // PoolGame: 26 px between racked neighbours
}
