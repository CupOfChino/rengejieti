@{
    table_dorothy = @{
        Id = 884101
        StockTraits = @(1009)
        Personality = @{ Id = 884241; Name = '乐观开朗'; Description = '遇到怪事，她往往先好奇，再去想自己该不该害怕。'; Flavor = '先听完故事。也许事情没有我们想得那么糟。' }
        Impact = @{ Pose = 'hurt'; Shift = -1; Lean = -3; Drop = 1 }
        Recover = @{ Pose = 'guard'; Shift = 0; Lean = -1; Drop = 1 }
        Beats = @(0.8, 0.8, 1.4)
    }
    table_coco = @{
        Id = 884102
        StockTraits = @()
        Personality = @{ Id = 884242; Name = '胆小而坚定'; Description = '她容易受惊，也会在害怕的时候握紧法杖，继续做她认定的事。'; Flavor = '害怕的时候，就从第一句祈祷词念起。' }
        Impact = @{ Pose = 'hurt'; Shift = 0; Lean = -1; Drop = 5 }
        Recover = @{ Pose = 'guard'; Shift = 0; Lean = 0; Drop = 2 }
        Beats = @(1.3, 0.8, 1.4)
    }
    table_lily = @{
        Id = 884103
        StockTraits = @()
        Personality = @{ Id = 884243; Name = '忍'; Description = '她把疼痛和委屈憋在心里。轮到自己护着谁时，才肯开口。'; Flavor = '没事。你站到我后面。' }
        Impact = @{ Pose = 'hurt'; Shift = -1; Lean = -3; Drop = 0 }
        Recover = @{ Pose = 'guard'; Shift = -1; Lean = 0; Drop = 0 }
        Beats = @(0.9, 0.6, 0.9)
    }
    table_xiaotang = @{
        Id = 884104
        StockTraits = @()
        Personality = @{ Id = 884244; Name = '天真'; Description = '她容易相信别人。受了惊吓会想哭，缓过来便又惦记手上的活。'; Flavor = '姐姐，你再等我一下。' }
        Impact = @{ Pose = 'hurt'; Shift = -3; Lean = -2; Drop = 5 }
        Recover = @{ Pose = 'hurt'; Shift = -1; Lean = 0; Drop = 2 }
        Beats = @(1.5, 0.7, 1.5)
    }
    table_emma = @{
        Id = 884105
        StockTraits = @(101)
        HitAtlas = 'emma-bent-hit-gesture'
        Grid = @(2, 1)
        ReferenceHeight = 48
        HeadEnd = 40
        FootTop = 74
        FootSplit = 32
        FootOffsets = @(-4, -6)
        Impact = @{ Column = 1; Row = 0; Shift = -1; HeadClear = 44; CheekEnd = 49; HandStart = 43; HeadOffset = @(4, 8) }
        Recover = @{ Column = 1; Row = 0; Shift = -1; HeadClear = 42; CheekEnd = 47; HandStart = 43; HeadOffset = @(4, 6); TorsoLift = 2 }
        Beats = @(1.6, 1.1, 0.5)
    }
    table_koishi = @{
        Id = 884106
        StockTraits = @()
        Personality = @{ Id = 884245; Name = '温柔'; Description = '她待人耐心。难过时会先低下眼，缓一口气，再若无其事地抬头。'; Flavor = '花在雨里会低头，等天晴就好。' }
        Impact = @{ Pose = 'hurt'; Shift = -1; Lean = 2; Drop = 5 }
        Recover = @{ Pose = 'hurt'; Shift = 0; Lean = 0; Drop = 1 }
        Beats = @(1.2, 0.8, 1.6)
    }
    table_jedaiti = @{
        Id = 884107
        StockTraits = @(107, 1009)
        HitAtlas = 'partner-hit-gestures'
        Grid = @(3, 2)
        ReferenceHeight = 55
        HeadEnd = 36
        FootTop = 75
        FootSplit = 32
        FootOffsets = @(-1, 0)
        Impact = @{ Column = 1; Row = 0; Shift = -1; HeadClear = 42; HeadOffset = @(0, 5) }
        Recover = @{ Column = 1; Row = 1; Shift = 0; HeadClear = 40; HeadOffset = @(0, 3) }
        Beats = @(1.4, 1.1, 0.5)
    }
    table_yeliu = @{
        Id = 884108
        StockTraits = @(112)
        HitAtlas = 'partner-hit-gestures'
        Grid = @(3, 2)
        ReferenceHeight = 53
        HeadEnd = 36
        FootTop = 76
        FootSplit = 32
        FootOffsets = @(-2, -1)
        Impact = @{ Column = 2; Row = 0; Shift = -2; HeadClear = 44; HeadOffset = @(-1, 7) }
        Recover = @{ Column = 2; Row = 1; Shift = -1; HeadClear = 42; HeadOffset = @(-1, 5) }
        Beats = @(1.5, 1.0, 0.5)
    }
}
