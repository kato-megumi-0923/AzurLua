local mod = { manages_status = true }

local step = 0
local waited = 0
local shotBase = ""   -- 本次截图的基名（不含扩展名）
local shotDir = ""
local lastSize = -1
local stable = 0

-- 隐藏 UI 并请求截图。整段跑在游戏 VM 里，只能单次扫描 Image 数组。
local PREP = [==[
local W, H = CS.UnityEngine.Screen.width, CS.UnityEngine.Screen.height
local dir = [[__OUTDIR__]]
CS.System.IO.Directory.CreateDirectory(dir)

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

-- 单次扫描，后续所有判断都复用这个数组
local imgs = CS.UnityEngine.Object.FindObjectsOfType(typeof(CS.UnityEngine.UI.Image))

-- 卡片背景范围，找不到就用兜底比例
local cx0, cx1, cy0, cy1 = nil, nil, nil, nil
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

local mx, my = (cx1 - cx0), (cy1 - cy0)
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

for i = 0, imgs.Length - 1 do
  local img = imgs[i]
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
      img.enabled = false
      hidden = hidden + 1
      saved[#saved + 1] = img
    end
  end)
end

L_GameTpl.__cardshot_saved = saved

-- 每张单独一份，不覆盖，方便连着截多只再批量裁
local ts = CS.System.DateTime.Now:ToString("yyyyMMdd_HHmmss")
local base = dir .. "\\raw_" .. ts
CS.System.IO.File.WriteAllText(base .. ".rect",
  string.format("%.6f %.6f %.6f %.6f", ox0 / W, oy0 / H, ox1 / W, oy1 / H))
CS.UnityEngine.ScreenCapture.CaptureScreenshot(base .. ".png", __SCALE__)
return base .. "|" .. hidden
]==]

-- 轮询文件大小，判断写盘是否结束
local POLL = [==[
local p = [[__PATH__]]
local ok, fi = pcall(function() return CS.System.IO.FileInfo(p) end)
if not ok or fi == nil or not fi.Exists then return "0" end
local ok2, len = pcall(function() return fi.Length end)
if not ok2 then return "0" end
return tostring(len)
]==]

local RESTORE = [==[
local saved = L_GameTpl.__cardshot_saved
local n = 0
if saved ~= nil then
  for i = 1, #saved do pcall(function() saved[i].enabled = true end); n = n + 1 end
end
L_GameTpl.__cardshot_saved = nil
return "restored " .. n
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

local function fill(code, path)
  return (code:gsub("__PATH__", function() return path end))
end

function mod.on_start(ctx)
  step = 0
  waited = 0
  lastSize = -1
  stable = 0
  shotBase = ""

  local scale = math.floor(ctx.setting("scale", 3))
  if scale < 1 then scale = 1 elseif scale > 4 then scale = 4 end

  shotDir = ctx.setting("outdir", "")
  if shotDir == nil or shotDir == "" then
    shotDir = "E:\\AzurLuaModLoader\\state\\kibo.cardshot"
  end

  local code = PREP:gsub("__OUTDIR__", function() return shotDir end)
  code = code:gsub("__SCALE__", tostring(scale))

  local res, err = run_game(ctx, code)
  if res == nil then
    ctx.report("failed", "截图请求失败：" .. tostring(err))
    step = 9
    return
  end
  shotBase = tostring(res):match("^([^|]+)") or ""
  local hidden = tostring(res):match("|(%d+)$") or "?"
  ctx.report("active", "已隐藏 " .. hidden .. " 个元素，等待写盘...")
  step = 1
end

function mod.on_tick(ctx, dt)
  if step == 9 then return end
  waited = waited + (dt or 0)

  -- 等文件写完：连续两次大小相同且非零才算完成，另有保底超时
  if step == 1 then
    local size = tonumber(run_game(ctx, fill(POLL, shotBase .. ".png")) or "0") or 0
    if size > 0 and size == lastSize then
      stable = stable + 1
    else
      stable = 0
    end
    lastSize = size
    if stable >= 2 or waited > 12 then
      step = 2
      waited = 0
    end
    return
  end

  -- 恢复 UI（与 on_stop 幂等，重复调用无害）
  if step == 2 then
    local res = run_game(ctx, RESTORE)
    local ok = shotBase ~= ""
    ctx.report(ok and "ready" or "failed",
      (ok and "截图完成：" or "截图异常：") .. shotBase .. ".png · " .. tostring(res))
    step = 3
  end
end

function mod.on_stop(ctx)
  -- 等待期内被停用、或中途报错时，UI 必须还原
  pcall(run_game, ctx, RESTORE)
  return true
end

return mod
