local mod = { manages_status = true }
local elapsed = 0
local interval = 0.5
local last = ""
local outdir = ""
local chunk = 20
local maxskin = 4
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
L_GameTpl.__ibseen = {}
L_GameTpl.__ibexported = 0
return tostring(#ids)
]==]

local CHUNK = [==[
local dir = [[__OUTDIR__]]
local maxskin = __MAXSKIN__
local size = __CHUNK__
CS.System.IO.Directory.CreateDirectory(dir)

local ids = L_GameTpl.__ibids
if ids == nil then return "no_ids|0|0|0" end
local cursor = L_GameTpl.__ibcursor or 0
local seen = L_GameTpl.__ibseen or {}
L_GameTpl.__ibseen = seen

local em = rawget(_G, "C_ExternalManager")
local last = math.min(cursor + size, #ids)

-- 1) 请求这一段所有物种的皮肤帧
for i = cursor + 1, last do
  local id = ids[i]
  -- 基础皮肤
  for f = 1, 8 do
    pcall(function()
      em.LoadAssetSync("UI/Texture/PetPixelIcon/tex_icon_pet_" .. id .. "_" .. f .. ".png", 2)
    end)
  end
  -- 异色皮肤
  for s = 1, maxskin do
    for f = 1, 8 do
      pcall(function()
        em.LoadAssetSync("UI/Texture/PetPixelIcon/tex_icon_pet_" .. id .. "_s" .. s .. "_" .. f .. ".png", 2)
      end)
    end
  end
end

-- 2) 导出本段范围内已就绪的精灵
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

local lo, hi = ids[cursor + 1], ids[last]
local sprites = CS.UnityEngine.Resources.FindObjectsOfTypeAll(typeof(CS.UnityEngine.Sprite))
for i = 0, sprites.Length - 1 do
  local s = sprites[i]
  local n = s.name
  if type(n) == "string" and not seen[n] then
    local id = tonumber(n:match("^tex_icon_pet_(%d+)_"))
    if id ~= nil and id >= lo and id <= hi then
      local base = n:match("^tex_icon_pet_%d+_%d+$") or n:match("^tex_icon_pet_%d+_s%d+_%d+$")
      if base then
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
end

L_GameTpl.__ibcursor = last
L_GameTpl.__ibexported = (L_GameTpl.__ibexported or 0) + exported
return table.concat({ tostring(last), tostring(#ids), tostring(L_GameTpl.__ibexported), tostring(failed) }, "|")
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
  chunk = math.floor(ctx.setting("chunk", 20))
  if chunk < 1 then chunk = 1 elseif chunk > 60 then chunk = 60 end
  maxskin = math.floor(ctx.setting("maxskin", 4))
  if maxskin < 1 then maxskin = 1 elseif maxskin > 8 then maxskin = 8 end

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
    local code = CHUNK:gsub("__OUTDIR__", function() return outdir end)
    code = code:gsub("__MAXSKIN__", tostring(maxskin))
    code = code:gsub("__CHUNK__", function() return tostring(chunk) end)

    local res, err = run_game(ctx, code)
    if res == nil then
      ctx.report("failed", "导出失败：" .. tostring(err))
      state = "done"
      return
    end

    local cur, total, exported, failed = tostring(res):match("^(%d+)|(%d+)|(%d+)|(%d+)$")
    if cur == nil then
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
  pcall(run_game, ctx, "L_GameTpl.__ibids = nil\nL_GameTpl.__ibcursor = nil\nL_GameTpl.__ibseen = nil\nreturn 'ok'")
  return true
end

return mod
