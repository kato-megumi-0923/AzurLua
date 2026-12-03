local mod = { manages_status = true }
local elapsed = 0
local interval = 0.2
local last = ""

-- 持续收割模式：每 1 秒导 1 张，扫描间隔约 3 秒。
-- 页面关闭后游戏会卸载精灵，所以必须在页面打开期间持续抓取。
local STEP = [==[
local dir = [[E:\AzurLuaModLoader\state\kibo.iconexport\icons]]
CS.System.IO.Directory.CreateDirectory(dir)

local seen = L_GameTpl.__iconseen
if seen == nil then seen = {}; L_GameTpl.__iconseen = seen end

local function export_one(spr, name)
  local tex = spr.texture
  local r = spr.textureRect
  local x, y = math.floor(r.x), math.floor(r.y)
  local w, h = math.floor(r.width), math.floor(r.height)
  local rt = CS.UnityEngine.RenderTexture(tex.width, tex.height, 0, CS.UnityEngine.RenderTextureFormat.ARGB32, CS.UnityEngine.RenderTextureReadWrite.Linear)
  CS.UnityEngine.Graphics.Blit(tex, rt)
  local prev = CS.UnityEngine.RenderTexture.active
  CS.UnityEngine.RenderTexture.active = rt
  local nt = CS.UnityEngine.Texture2D(w, h, CS.UnityEngine.TextureFormat.RGBA32, false)
  nt:ReadPixels(CS.UnityEngine.Rect(x, y, w, h), 0, 0)
  nt:Apply()
  CS.UnityEngine.RenderTexture.active = prev
  rt:Release()
  local png = CS.UnityEngine.ImageConversion.EncodeToPNG(nt)
  CS.System.IO.File.WriteAllBytes(dir .. "\\" .. name .. ".png", png)
  seen[name] = true
end

local co = L_GameTpl.__iconco
if co == nil then
  co = coroutine.create(function()
    while true do
      local queue = {}
      pcall(function()
        local sprites = CS.UnityEngine.Resources.FindObjectsOfTypeAll(typeof(CS.UnityEngine.Sprite))
        for i = 0, sprites.Length - 1 do
          local s = sprites[i]
          local n = s.name
          if type(n) == "string" and (n:match("^tex_icon_pet_%d+_%d+$") or n:match("^tex_icon_pet_%d+_s%d+_%d+$")) and not seen[n] then
            queue[#queue + 1] = { name = n, spr = s }
          end
        end
      end)
      for _, e in ipairs(queue) do
        pcall(export_one, e.spr, e.name)
        coroutine.yield(#queue)
      end
      for _ = 1, 3 do coroutine.yield(0) end
    end
  end)
  L_GameTpl.__iconco = co
end

local ok, pending = coroutine.resume(co)
if not ok then L_GameTpl.__iconco = nil end
local n = 0
for _ in pairs(seen) do n = n + 1 end
return "pending=" .. tostring(pending or 0) .. "|seen=" .. n .. (ok and "" or ("|err=" .. tostring(pending)))
]==]

function mod.on_start(ctx)
  elapsed = 0
  last = ""
  local rate = math.floor(ctx.setting("rate", 5))
  if rate < 1 then rate = 1 elseif rate > 20 then rate = 20 end
  interval = 1.0 / rate
  ctx.report("active", "持续收割中：翻页时自动抓取（" .. rate .. " 张/秒）")
end

function mod.on_tick(ctx, dt)
  elapsed = elapsed + (dt or 0)
  if elapsed < interval then return end
  elapsed = 0

  local g = ctx.game
  local lm = g.find("Lens.Framework.Managers", "LuaManager")
  if not lm then return end
  local ok_started, started = pcall(g.invoke, lm, "IsLuaStarted", {})
  if not ok_started or not started then return end

  local ok, arr = pcall(g.invoke, lm, "DoString", { "System.String" }, STEP)
  if not ok or not arr then return end
  local okv, res = pcall(g.invoke, arr, "GetValue", { "System.Int32" }, 0)
  if not okv or type(res) ~= "string" then return end

  local seen = tonumber(res:match("seen=(%d+)") or "0")
  local pending = tonumber(res:match("pending=(%d+)") or "0")
  local text = "持续收割中 · 本次会话 " .. tostring(seen) .. " 张" .. (pending > 0 and ("，待处理 " .. tostring(pending)) or "")
  if text ~= last then
    last = text
    ctx.report("active", text)
  end
end

function mod.on_stop(ctx)
  return true
end

return mod
