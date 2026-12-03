local mod = { manages_status = true }
local step = 0
local waited = 0
local scale = 3

-- 1) 读取卡片屏幕范围 + 隐藏 UI，然后请求 3 倍超采样截图
local SHOOT = [==[
local W, H = CS.UnityEngine.Screen.width, CS.UnityEngine.Screen.height

local function rect(rt)
  local arr = CS.System.Array.CreateInstance(typeof(CS.UnityEngine.Vector3), 4)
  rt:GetWorldCorners(arr)
  local cv = rt:GetComponentInParent(typeof(CS.UnityEngine.Canvas))
  local cam = nil
  if cv ~= nil then cam = cv.worldCamera end
  local x0, x1, y0, y1 = 1e9, -1e9, 1e9, -1e9
  for i = 0, 3 do
    local v = arr:GetValue(i)
    local sp
    if cam ~= nil then sp = CS.UnityEngine.RectTransformUtility.WorldToScreenPoint(cam, v) else sp = v end
    x0 = math.min(x0, sp.x); x1 = math.max(x1, sp.x)
    y0 = math.min(y0, sp.y); y1 = math.max(y1, sp.y)
  end
  return x0, x1, y0, y1
end

-- 卡片背景（tex_petget_bg*）的屏幕范围，找不到就用兜底比例
local cx0, cx1, cy0, cy1 = nil, nil, nil, nil
local imgs = CS.UnityEngine.Object.FindObjectsOfType(typeof(CS.UnityEngine.UI.Image))
for i = 0, imgs.Length - 1 do
  local c = imgs[i]
  local ok, nm = pcall(function() return c.sprite.name end)
  if ok and type(nm) == "string" and nm:find("^tex_pet_kibo_card_background") then
    local ax0, ax1, ay0, ay1 = rect(c.rectTransform)
    if (ax1 - ax0) > W * 0.10 and (ay1 - ay0) > H * 0.20 and ax0 > W * 0.5 then
      cx0, cx1, cy0, cy1 = ax0, ax1, ay0, ay1
      break
    end
  end
end
if cx0 == nil then
  cx0, cx1 = W * 0.800, W * 0.980
  cy0, cy1 = H * 0.470, H * 0.872
end

-- 立绘会溢出卡片边框，按固定比例外扩
local mx = (cx1 - cx0)
local my = (cy1 - cy0)
local ox0 = math.max(0, cx0 - mx * 0.324)
local ox1 = math.min(W, cx1 + mx * 0.005)
local oy0 = math.max(0, cy0 + my * 0.013)
local oy1 = math.min(H, cy1 + my * 0.041)

local hidden = 0
local saved = {}

local tmps = CS.UnityEngine.Object.FindObjectsOfType(typeof(CS.TMPro.TextMeshProUGUI))
for i = 0, tmps.Length - 1 do
  local t = tmps[i]
  if pcall(function() return t.enabled end) and t.enabled then
    t.enabled = false; hidden = hidden + 1; saved[#saved + 1] = t
  end
end

local blockSprite = {
  ["tex_common_icon_lock02"] = true, ["tex_pet_icon_clothes"] = true,
  ["tex_pet_bg_clothes_iconbg"] = true, ["tex_pet_icon_yise"] = true,
  ["tex_pet_icon_shanguang"] = true, ["tex_pet_bg_lockbg1"] = true,
  ["tex_pet_bg_favorability"] = true, ["tex_pet_bg_roundbg2"] = true,
  ["tex_pet_bg_lockbg"] = true,
}
local blockGO = { element = true, subElement = true, elementBg = true, elementFrame = true }

local function underTrainCell(t)
  local cur = t
  for _ = 1, 3 do
    if cur == nil then return false end
    local n = cur.name
    if type(n) == "string" and n:find("cellPetTrainOption", 1, true) then return true end
    cur = cur.parent
  end
  return false
end

local imgs2 = CS.UnityEngine.Object.FindObjectsOfType(typeof(CS.UnityEngine.UI.Image))
for i = 0, imgs2.Length - 1 do
  local img = imgs2[i]
  pcall(function()
    if not img.enabled then return end
    local hit = blockGO[img.gameObject.name] == true
    local spr = img.sprite
    if not hit and spr ~= nil then
      local nm = spr.name
      hit = blockSprite[nm] == true
        or nm:lower():find("icon") ~= nil
        or nm:find("^tex_kibofruit_filter_six_") ~= nil
    end
    if not hit then hit = underTrainCell(img.transform) end
    if not hit then
      local ax0, ax1, ay0, ay1 = rect(img.rectTransform)
      local w, h = (ax1 - ax0), (ay1 - ay0)
      local cxx, cyy = (ax0 + ax1) / 2, (ay0 + ay1) / 2
      if cxx > W * 0.70 and cxx < W * 0.82 and (cyy > H * 0.845 or cyy < H * 0.43) and math.max(w, h) < W * 0.156 then
        hit = true
      end
      if not hit and ax1 > W * 0.70 and ax0 < W * 0.83 and ay1 > H * 0.44 and ay0 < H * 0.82 and math.max(w, h) < W * 0.066 then
        hit = true
      end
    end
    if hit then
      img.enabled = false; hidden = hidden + 1; saved[#saved + 1] = img
    end
  end)
end

L_GameTpl.__cardshot_saved = saved

local dir = [[E:\AzurLuaModLoader\state\kibo.cardshot]]
CS.System.IO.Directory.CreateDirectory(dir)
local rectText = string.format("%.6f %.6f %.6f %.6f", ox0 / W, oy0 / H, ox1 / W, oy1 / H)
CS.System.IO.File.WriteAllText(dir .. "\\rect.txt", rectText)

local p = dir .. "\\raw.png"
CS.System.IO.File.Delete(p)
CS.UnityEngine.ScreenCapture.CaptureScreenshot(p, __SCALE__)
return "hidden " .. hidden .. " rect " .. rectText
]==]

-- 2) 恢复 UI
local RESTORE = [==[
local saved = L_GameTpl.__cardshot_saved
local n = 0
if saved ~= nil then
  for i = 1, #saved do pcall(function() saved[i].enabled = true end); n = n + 1 end
end
L_GameTpl.__cardshot_saved = nil
return "restored " .. n
]==]

local function scale_value(ctx)
  local v = math.floor(ctx.setting("scale", 3))
  if v < 1 then v = 1 elseif v > 4 then v = 4 end
  return v
end

function mod.on_start(ctx)
  step = 0
  waited = 0
  scale = scale_value(ctx)
  ctx.report("active", "隐藏 UI 并截图（" .. scale .. " 倍超采样）...")
end

function mod.on_tick(ctx, dt)
  local g = ctx.game
  local lm = g.find("Lens.Framework.Managers", "LuaManager")
  if not lm then return end
  local okS, started = pcall(g.invoke, lm, "IsLuaStarted", {})
  if not okS or not started then return end

  local function run(code)
    local ok, arr = pcall(g.invoke, lm, "DoString", { "System.String" }, code)
    if not ok or not arr then return nil, tostring(arr) end
    local okv, res = pcall(g.invoke, arr, "GetValue", { "System.Int32" }, 0)
    if not okv then return nil, tostring(res) end
    return res
  end

  if step == 0 then
    local res, err = run(SHOOT:gsub("__SCALE__", tostring(scale)))
    ctx.log("shoot: " .. tostring(res) .. " " .. tostring(err or ""))
    if res == nil then
      ctx.report("failed", tostring(err))
      step = 9
      return
    end
    step = 1
    waited = 0
    return
  end

  if step == 1 then
    waited = waited + (dt or 0)
    if waited < 2.5 then return end
    local res = run(RESTORE)
    ctx.report("ready", "截图完成：" .. tostring(res) .. " · 跑 tools/cardshot.py 裁切")
    step = 2
  end
end

function mod.on_stop(ctx) return true end
return mod
