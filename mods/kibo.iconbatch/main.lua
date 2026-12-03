local mod = { manages_status = true }
local elapsed = 0
local interval = 0.4
local last = ""
local outdir = ""
local chunk = 5
local maxskin = 4
local unloadEvery = 8
local state = "init"

-- 主动加载 + 导出。
-- 关键：像素图标的真实路径是 UI/Texture/PetPixelIcon/，不是配置表里写的 UI/Icon/。
-- 路径对了 LoadAssetSync 才会完成（之前一直挂在 Pending 就是因为前缀错）。
local INIT = [==[
local tpl = L_GameTpl:getPetTpl()
local all = tpl:getAllTpl()
-- getAllTpl 返回的是按 id 作键的表，不是数组
local ids = {}
for k, v in pairs(all) do
  if type(k) == "number" then ids[#ids + 1] = k end
end
table.sort(ids)
L_GameTpl.__ibids = ids
L_GameTpl.__ibcursor = 0
L_GameTpl.__ibphase = 1
L_GameTpl.__ibbatches = 0
L_GameTpl.__ibseen = {}
L_GameTpl.__ibexported = 0
return tostring(#ids)
]==]

-- 每个批次分三步，避免一次性把 8 帧全请求出去：
--   phase 1  只请求首帧，用来判断这套皮肤到底存不存在
--   phase 2  对已确认存在的皮肤补齐 2..8 帧
--   phase 3  导出并推进游标
local PHASE = [==[
local dir = [[__OUTDIR__]]
local maxskin = __MAXSKIN__
local size = __CHUNK__
local unloadEvery = __UNLOAD__
CS.System.IO.Directory.CreateDirectory(dir)

local ids = L_GameTpl.__ibids
if ids == nil then return "0|0|0|0|0" end
local cursor = L_GameTpl.__ibcursor or 0
local phase = L_GameTpl.__ibphase or 1
local seen = L_GameTpl.__ibseen or {}
L_GameTpl.__ibseen = seen
local em = rawget(_G, "C_ExternalManager")

local last = math.min(cursor + size, #ids)
local lo, hi = ids[cursor + 1] or 0, ids[last] or 0

local function path(id, skin, f)
  if skin and skin > 0 then
    return "UI/Texture/PetPixelIcon/tex_icon_pet_" .. id .. "_s" .. skin .. "_" .. f .. ".png"
  end
  return "UI/Texture/PetPixelIcon/tex_icon_pet_" .. id .. "_" .. f .. ".png"
end

-- 本批范围内已经加载出来的 (id, skin) 组合
local function loaded_set()
  local set = {}
  local sprites = CS.UnityEngine.Resources.FindObjectsOfTypeAll(typeof(CS.UnityEngine.Sprite))
  for i = 0, sprites.Length - 1 do
    local ok, n = pcall(function() return sprites[i].name end)
    if ok and type(n) == "string" then
      local id, sk = n:match("^tex_icon_pet_(%d+)_s(%d+)_%d+$")
      if id == nil then
        id = n:match("^tex_icon_pet_(%d+)_%d+$")
        sk = "0"
      end
      if id ~= nil then
        local pid = tonumber(id)
        if pid ~= nil and pid >= lo and pid <= hi then
          set[pid] = set[pid] or {}
          set[pid][tonumber(sk)] = true
        end
      end
    end
  end
  return set
end

if phase == 1 then
  -- 只探首帧：不存在的皮肤不会再留下 7 个挂起请求
  for i = cursor + 1, last do
    local id = ids[i]
    pcall(function() em.LoadAssetSync(path(id, 0, 1), 2) end)
    for s = 1, maxskin do
      pcall(function() em.LoadAssetSync(path(id, s, 1), 2) end)
    end
  end
  L_GameTpl.__ibphase = 2

elseif phase == 2 then
  -- 已确认存在的皮肤补齐 2..8 帧
  local set = loaded_set()
  for i = cursor + 1, last do
    local id = ids[i]
    local skins = set[id]
    if skins ~= nil then
      for s = 0, maxskin do
        if skins[s] then
          for f = 2, 8 do
            pcall(function() em.LoadAssetSync(path(id, s, f), 2) end)
          end
        end
      end
    end
  end
  L_GameTpl.__ibphase = 3

else
  L_GameTpl.__ibphase = 1
end

-- 每个阶段都导出一次，兜住上一阶段还没落地的帧
local exported, failed = 0, 0
local function export_one(spr, name)
  local tex = spr.texture
  local r = spr.textureRect
  local x, y = math.floor(r.x), math.floor(r.y)
  local w, h = math.floor(r.width), math.floor(r.height)
  if w <= 0 or h <= 0 then return false end
  local rt = CS.UnityEngine.RenderTexture(tex.width, tex.height, 0,
    CS.UnityEngine.RenderTextureFormat.ARGB32, CS.UnityEngine.RenderTextureReadWrite.Linear)
  local prev = CS.UnityEngine.RenderTexture.active
  local nt = nil
  local ok = pcall(function()
    CS.UnityEngine.Graphics.Blit(tex, rt)
    CS.UnityEngine.RenderTexture.active = rt
    nt = CS.UnityEngine.Texture2D(w, h, CS.UnityEngine.TextureFormat.RGBA32, false)
    nt:ReadPixels(CS.UnityEngine.Rect(x, y, w, h), 0, 0)
    nt:Apply()
    local png = CS.UnityEngine.ImageConversion.EncodeToPNG(nt)
    CS.System.IO.File.WriteAllBytes(dir .. "\\" .. name .. ".png", png)
  end)
  pcall(function() CS.UnityEngine.RenderTexture.active = prev end)
  pcall(function() rt:Release() end)
  pcall(function() CS.UnityEngine.Object.Destroy(rt) end)
  if nt ~= nil then pcall(function() CS.UnityEngine.Object.Destroy(nt) end) end
  return ok
end

local sprites = CS.UnityEngine.Resources.FindObjectsOfTypeAll(typeof(CS.UnityEngine.Sprite))
for i = 0, sprites.Length - 1 do
  local s = sprites[i]
  local n = s.name
  if type(n) == "string" and not seen[n] then
    if n:match("^tex_icon_pet_%d+_%d+$") or n:match("^tex_icon_pet_%d+_s%d+_%d+$") then
      if CS.System.IO.File.Exists(dir .. "\\" .. n .. ".png") then
        seen[n] = true
      else
        if export_one(s, n) then
          seen[n] = true
          exported = exported + 1
        else
          failed = failed + 1
        end
      end
    end
  end
end

L_GameTpl.__ibexported = (L_GameTpl.__ibexported or 0) + exported

if phase == 3 then
  L_GameTpl.__ibcursor = last
  L_GameTpl.__ibbatches = (L_GameTpl.__ibbatches or 0) + 1
  -- 分批只是摊平卡顿，资产本身还留在内存里，隔几批清一次
  if unloadEvery > 0 and L_GameTpl.__ibbatches % unloadEvery == 0 then
    pcall(function() CS.UnityEngine.Resources.UnloadUnusedAssets() end)
  end
end

return table.concat({
  tostring(phase),
  tostring(L_GameTpl.__ibcursor or 0),
  tostring(#ids),
  tostring(L_GameTpl.__ibexported),
  tostring(failed),
}, "|")
]==]

local function run_game(ctx, code)
  local g = ctx.game
  local lm = g.find("Lens.Framework.Managers", "LuaManager")
  if not lm then return nil, "no LuaManager" end
  local okS, started = pcall(g.invoke, lm, "IsLuaStarted", {})
  if not okS or not started then return nil, "lua not started" end
  local ok, arr = pcall(g.invoke, lm, "DoString", { "System.String" }, code)
  if not ok or not arr then return nil, tostring(arr) end
  local okv, res = pcall(g.invoke, arr, "GetValue", { "System.Int32" }, 0)
  if not okv then return nil, tostring(res) end
  return res
end

function mod.on_start(ctx)
  elapsed = 0
  last = ""
  state = "init"

  outdir = ctx.setting("outdir", "")
  if outdir == nil or outdir == "" then
    outdir = "E:\\AzurLuaModLoader\\state\\kibo.iconbatch\\icons"
  end

  chunk = math.floor(ctx.setting("chunk", 5))
  if chunk < 1 then chunk = 1 elseif chunk > 60 then chunk = 60 end

  maxskin = math.floor(ctx.setting("maxskin", 4))
  if maxskin < 0 then maxskin = 0 elseif maxskin > 8 then maxskin = 8 end

  unloadEvery = math.floor(ctx.setting("unload_every", 8))
  if unloadEvery < 0 then unloadEvery = 0 elseif unloadEvery > 50 then unloadEvery = 50 end

  ctx.report("active", "枚举物种...")
end

function mod.on_tick(ctx, dt)
  elapsed = elapsed + (dt or 0)
  if elapsed < interval then return end
  elapsed = 0

  if state == "init" then
    local total = run_game(ctx, INIT)
    if total == nil or tonumber(total) == nil then
      ctx.report("failed", "枚举失败：" .. tostring(total))
      state = "done"
      return
    end
    ctx.report("active", "共 " .. total .. " 个物种，开始加载...")
    state = "run"
    return
  end

  if state == "run" then
    local code = PHASE:gsub("__OUTDIR__", function() return outdir end)
    code = code:gsub("__MAXSKIN__", tostring(maxskin))
    code = code:gsub("__CHUNK__", function() return tostring(chunk) end)
    code = code:gsub("__UNLOAD__", tostring(unloadEvery))

    local res, err = run_game(ctx, code)
    if res == nil then
      ctx.report("failed", "导出失败：" .. tostring(err))
      state = "done"
      return
    end

    local phase, cur, total, exported, failed =
      tostring(res):match("^(%d+)|(%d+)|(%d+)|(%d+)|(%d+)$")
    if phase == nil then
      ctx.report("failed", "返回值异常：" .. tostring(res))
      state = "done"
      return
    end

    local text = "进度 " .. cur .. "/" .. total .. " · 已导出 " .. exported .. " 张"
    if tonumber(failed) > 0 then text = text .. " · 失败 " .. failed end
    if text ~= last then
      last = text
      ctx.report("active", text)
    end

    if tonumber(cur) >= tonumber(total) then
      ctx.report("ready", "完成 · 共导出 " .. exported .. " 张")
      state = "done"
    end
  end
end

function mod.on_stop(ctx)
  pcall(run_game, ctx,
    "L_GameTpl.__ibids = nil\nL_GameTpl.__ibcursor = nil\nL_GameTpl.__ibphase = nil\n" ..
    "L_GameTpl.__ibseen = nil\nL_GameTpl.__ibbatches = nil\nreturn 'ok'")
  return true
end

return mod
