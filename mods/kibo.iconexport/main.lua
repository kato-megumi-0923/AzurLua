local mod = { manages_status = true }
local elapsed = 0
local interval = 0.2
local last = ""
local outdir = ""

-- 持续收割：翻页期间不断扫描已加载的精灵，页面关闭后游戏会卸载它们。
-- 这段代码跑在游戏自己的 Lua VM 里（CS.* 只在那里存在），
-- 模组侧只负责节流和状态上报。
local STEP = [==[
local dir = [[__OUTDIR__]]
CS.System.IO.Directory.CreateDirectory(dir)

local seen = L_GameTpl.__iconseen
if seen == nil then seen = {}; L_GameTpl.__iconseen = seen end

local function file_of(name)
  return dir .. "\\" .. name .. ".png"
end

local function export_one(spr, name)
  local tex = spr.texture
  local r = spr.textureRect
  local x, y = math.floor(r.x), math.floor(r.y)
  local w, h = math.floor(r.width), math.floor(r.height)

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
    CS.System.IO.File.WriteAllBytes(file_of(name), png)
  end)

  -- Release 只归还表面，托管对象本身要 Destroy，否则连续导出会累积原生纹理。
  pcall(function() CS.UnityEngine.RenderTexture.active = prev end)
  pcall(function() rt:Release() end)
  pcall(function() CS.UnityEngine.Object.Destroy(rt) end)
  if nt ~= nil then pcall(function() CS.UnityEngine.Object.Destroy(nt) end) end

  if ok then seen[name] = true end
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
          if type(n) == "string"
             and (n:match("^tex_icon_pet_%d+_%d+$") or n:match("^tex_icon_pet_%d+_s%d+_%d+$"))
             and not seen[n] then
            -- 重启游戏后内存表是空的，磁盘上已有的文件不该重导一遍。
            if CS.System.IO.File.Exists(file_of(n)) then
              seen[n] = true
            else
              queue[#queue + 1] = { name = n, spr = s }
            end
          end
        end
      end)
      for i, e in ipairs(queue) do
        pcall(export_one, e.spr, e.name)
        coroutine.yield(#queue - i)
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

  outdir = ctx.setting("outdir", "")
  if outdir == nil or outdir == "" then
    outdir = "E:\\AzurLuaModLoader\\state\\kibo.iconexport\\icons"
  end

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

  -- 用函数式替换，避免路径里的 % 被当成捕获组
  local code = STEP:gsub("__OUTDIR__", function() return outdir end)

  local ok, arr = pcall(g.invoke, lm, "DoString", { "System.String" }, code)
  if not ok or not arr then return end
  local okv, res = pcall(g.invoke, arr, "GetValue", { "System.Int32" }, 0)
  if not okv or type(res) ~= "string" then return end

  local seen = tonumber(res:match("seen=(%d+)") or "0")
  local pending = tonumber(res:match("pending=(%d+)") or "0")
  local text = "持续收割中 · 本次会话 " .. tostring(seen) .. " 张"
    .. (pending > 0 and ("，待处理 " .. tostring(pending)) or "")
  if text ~= last then
    last = text
    ctx.report("active", text)
  end
end

function mod.on_stop(ctx)
  -- 停用时要摘掉挂在游戏全局表上的协程，否则它会一直留在那边。
  local g = ctx.game
  local lm = g.find("Lens.Framework.Managers", "LuaManager")
  if lm then
    pcall(g.invoke, lm, "DoString", { "System.String" },
      "L_GameTpl.__iconco = nil\nL_GameTpl.__iconseen = nil\nreturn 'ok'")
  end
  return true
end

return mod
