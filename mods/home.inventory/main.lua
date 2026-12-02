local mod = { manages_status = true }
local step = 0
local elapsed = 0
local last_summary = ""
local last_inv = nil
local last_pet = nil
local export_count = 0

local XLUA_EXPORT = [[
local function json_str(s)
  s = tostring(s or "")
  s = s:gsub("\\", "\\\\"):gsub('"', '\\"'):gsub("\r", "\\r"):gsub("\n", "\\n"):gsub("\t", "\\t")
  return '"' .. s .. '"'
end

local function json_val(v, depth)
  depth = depth or 0
  if depth > 4 then return "null" end
  local tv = type(v)
  if tv == "nil" then return "null"
  elseif tv == "boolean" then return v and "true" or "false"
  elseif tv == "number" then
    if v ~= v or v == math.huge or v == -math.huge then return "0" end
    if math.floor(v) == v and math.abs(v) < 9e15 then return string.format("%d", v) end
    return tostring(v)
  elseif tv == "string" then return json_str(v)
  elseif tv == "table" then
    local n, is_arr = 0, true
    for k in pairs(v) do
      n = n + 1
      if type(k) ~= "number" or k < 1 or math.floor(k) ~= k then is_arr = false end
    end
    if is_arr and n > 0 then
      for i = 1, n do if v[i] == nil then is_arr = false; break end end
    end
    local parts = {}
    if is_arr then
      for i = 1, n do parts[#parts + 1] = json_val(v[i], depth + 1) end
      return "[" .. table.concat(parts, ",") .. "]"
    else
      local ks = {}
      for k in pairs(v) do
        if type(v[k]) ~= "function" and type(v[k]) ~= "userdata" then ks[#ks + 1] = k end
      end
      table.sort(ks, function(a, b) return tostring(a) < tostring(b) end)
      for i = 1, #ks do
        local k = ks[i]
        parts[#parts + 1] = json_str(tostring(k)) .. ":" .. json_val(v[k], depth + 1)
      end
      return "{" .. table.concat(parts, ",") .. "}"
    end
  end
  return json_str(tostring(v))
end

local commonTpl = nil
if type(L_GameTpl) == "table" then
  local ok, t = pcall(function() return L_GameTpl:getCommonItemTpl() end)
  if ok then commonTpl = t end
end

local function lookup_item_meta(id)
  local name, bagType, itemType, rarity = "", 0, 0, 0
  if commonTpl then
    local ok, row = pcall(function() return commonTpl:getTplById(id) end)
    if ok and row then
      local ok1, n = pcall(function() return commonTpl:getName(row) end)
      if ok1 and type(n) == "string" then name = n end
      local ok2, bt = pcall(function() return commonTpl:getBagType(row) end)
      if ok2 and type(bt) == "number" then bagType = bt end
      local ok3, it = pcall(function() return commonTpl:getType(row) end)
      if ok3 and type(it) == "number" then itemType = it end
      local ok4, r = pcall(function() return commonTpl:getRarity(row) end)
      if ok4 and type(r) == "number" then rarity = r end
    end
  end
  return name, bagType, itemType, rarity
end

local by_id = {}
local function add_item(id, count, source)
  id = tonumber(id) or 0
  count = tonumber(count) or 0
  if id <= 0 or count <= 0 then return end
  local rec = by_id[id]
  if not rec then
    local name, bagType, itemType, rarity = lookup_item_meta(id)
    rec = {
      id = id,
      name = name,
      count = 0,
      bag_count = 0,
      seed_warehouse_count = 0,
      bag_type = bagType,
      item_type = itemType,
      rarity = rarity
    }
    by_id[id] = rec
  end
  rec.count = rec.count + count
  if source == "bag" then
    rec.bag_count = rec.bag_count + count
  elseif source == "seed_warehouse" then
    rec.seed_warehouse_count = rec.seed_warehouse_count + count
  end
end

-- 1. 读取普通背包 (C_BagMgr)
if C_BagMgr ~= nil then
  local okDict, dict = pcall(function() return C_BagMgr:getAllItem() end)
  if okDict and dict ~= nil then
    local okEnum, e = pcall(function() return dict:GetEnumerator() end)
    if okEnum and e ~= nil then
      while e:MoveNext() do
        local kv = e.Current
        local id = kv.Key
        local okNum, num = pcall(function() return C_BagMgr:getItemNumByItemId(id) end)
        if not okNum or type(num) ~= "number" then
          local okNum2, num2 = pcall(function() return C_BagMgr:getItemNum(id) end)
          num = (okNum2 and type(num2) == "number") and num2 or 0
        end
        if num > 0 then
          add_item(id, num, "bag")
        end
      end
      pcall(function() e:Dispose() end)
    end
  end
end

-- 2. 读取耕作小屋种子仓库 (HomeStore.GetBuildDatas -> HomeBuildData.auto.seeds)
local seed_warehouse = {}
local seed_by_id = {}
local function read_common_item(ci)
  if ci == nil then return 0, 0 end
  local id, num = 0, 0
  for _, k in ipairs({ "itemId", "itemid", "item_id", "id", "configId", "config_id" }) do
    local ok, v = pcall(function() return ci[k] end)
    if ok and type(v) == "number" and v > 0 then id = v; break end
  end
  for _, k in ipairs({ "itemNum", "itemnum", "item_num", "num", "count", "itemCount" }) do
    local ok, v = pcall(function() return ci[k] end)
    if ok and type(v) == "number" and v > 0 then num = v; break end
  end
  return id, num
end

if type(L_HomeStore) == "table" then
  local okCs, cs = pcall(function() return L_HomeStore:getCsHomeStore() end)
  if okCs and cs ~= nil then
    local okBuilds, dict = pcall(function() return cs:GetBuildDatas() end)
    if okBuilds and dict ~= nil then
      local okEnum, e = pcall(function() return dict:GetEnumerator() end)
      if okEnum and e ~= nil then
        while e:MoveNext() do
          local b = e.Current.Value
          local okAuto, auto = pcall(function() return b.auto end)
          if okAuto and auto ~= nil then
            local okSeeds, seeds = pcall(function() return auto.seeds end)
            if okSeeds and seeds ~= nil then
              local okCnt, cnt = pcall(function() return seeds.Count end)
              if okCnt and type(cnt) == "number" and cnt > 0 then
                for i = 0, cnt - 1 do
                  local okItem, ci = pcall(function() return seeds[i] end)
                  if okItem and ci ~= nil then
                    local sid, snum = read_common_item(ci)
                    if sid > 0 and snum > 0 then
                      add_item(sid, snum, "seed_warehouse")
                      seed_by_id[sid] = (seed_by_id[sid] or 0) + snum
                    end
                  end
                end
              end
            end
          end
        end
        pcall(function() e:Dispose() end)
      end
    end
  end
end

local items = {}
for _, rec in pairs(by_id) do items[#items + 1] = rec end
table.sort(items, function(a, b) return a.id < b.id end)

for sid, snum in pairs(seed_by_id) do
  local name, bagType, itemType, rarity = lookup_item_meta(sid)
  seed_warehouse[#seed_warehouse + 1] = {
    id = sid,
    name = name,
    count = snum,
    bag_type = bagType,
    item_type = itemType,
    rarity = rarity
  }
end
table.sort(seed_warehouse, function(a, b) return a.id < b.id end)

-- 3. 读取家园建筑库存
local buildings = {}
if type(L_HomeStore) == "table" and type(L_HomeStore.data) == "table" and type(L_HomeStore.data.buildingBag) == "table" then
  for bid, bdata in pairs(L_HomeStore.data.buildingBag) do
    local id = tonumber(bdata.build_id or bid) or 0
    local total = tonumber(bdata.total_num) or 0
    local used = tonumber(bdata.used_num) or 0
    if id > 0 and (total > 0 or used > 0) then
      buildings[#buildings + 1] = {
        id = id,
        total = total,
        used = used,
        available = math.max(0, total - used)
      }
    end
  end
end
table.sort(buildings, function(a, b) return a.id < b.id end)

local out = {}
out[#out + 1] = "{"
out[#out + 1] = '  "schema": 2,'
out[#out + 1] = '  "item_count": ' .. #items .. ','
out[#out + 1] = '  "seed_warehouse_count": ' .. #seed_warehouse .. ','
out[#out + 1] = '  "home_building_count": ' .. #buildings .. ','
out[#out + 1] = '  "items": ['
for i = 1, #items do
  local it = items[i]
  local comma = (i < #items) and "," or ""
  out[#out + 1] = string.format(
    '    {"id": %d, "name": %s, "count": %d, "bag_count": %d, "seed_warehouse_count": %d, "bag_type": %d, "item_type": %d, "rarity": %d}%s',
    it.id, json_str(it.name), it.count, it.bag_count, it.seed_warehouse_count, it.bag_type, it.item_type, it.rarity, comma
  )
end
out[#out + 1] = "  ],"
out[#out + 1] = '  "seed_warehouse": ['
for i = 1, #seed_warehouse do
  local sw = seed_warehouse[i]
  local comma = (i < #seed_warehouse) and "," or ""
  out[#out + 1] = string.format(
    '    {"id": %d, "name": %s, "count": %d, "bag_type": %d, "item_type": %d, "rarity": %d}%s',
    sw.id, json_str(sw.name), sw.count, sw.bag_type, sw.item_type, sw.rarity, comma
  )
end
out[#out + 1] = "  ],"
out[#out + 1] = '  "home_buildings": ['
for i = 1, #buildings do
  local b = buildings[i]
  local comma = (i < #buildings) and "," or ""
  out[#out + 1] = string.format(
    '    {"id": %d, "total": %d, "used": %d, "available": %d}%s',
    b.id, b.total, b.used, b.available, comma
  )
end
out[#out + 1] = "  ]"
out[#out + 1] = "}"

return table.concat(out, "\n") .. "\n"
]]

local XLUA_PET_EXPORT = [[
local function json_str(s)
  s = tostring(s or "")
  s = s:gsub("\\", "\\\\"):gsub('"', '\\"'):gsub("\r", "\\r"):gsub("\n", "\\n"):gsub("\t", "\\t")
  return '"' .. s .. '"'
end

local function json_val(v, depth)
  depth = depth or 0
  if depth > 4 then return "null" end
  local tv = type(v)
  if tv == "nil" then return "null"
  elseif tv == "boolean" then return v and "true" or "false"
  elseif tv == "number" then
    if v ~= v or v == math.huge or v == -math.huge then return "0" end
    if math.floor(v) == v and math.abs(v) < 9e15 then return string.format("%d", v) end
    return tostring(v)
  elseif tv == "string" then return json_str(v)
  elseif tv == "table" then
    local n, is_arr = 0, true
    for k in pairs(v) do
      n = n + 1
      if type(k) ~= "number" or k < 1 or math.floor(k) ~= k then is_arr = false end
    end
    if is_arr and n > 0 then
      for i = 1, n do if v[i] == nil then is_arr = false; break end end
    end
    local parts = {}
    if is_arr then
      for i = 1, n do parts[#parts + 1] = json_val(v[i], depth + 1) end
      return "[" .. table.concat(parts, ",") .. "]"
    else
      local ks = {}
      for k in pairs(v) do
        if type(v[k]) ~= "function" and type(v[k]) ~= "userdata" then ks[#ks + 1] = k end
      end
      table.sort(ks, function(a, b) return tostring(a) < tostring(b) end)
      for i = 1, #ks do
        local k = ks[i]
        parts[#parts + 1] = json_str(tostring(k)) .. ":" .. json_val(v[k], depth + 1)
      end
      return "{" .. table.concat(parts, ",") .. "}"
    end
  end
  return json_str(tostring(v))
end

-- 先建立 建筑GUID -> {build_id, block_id}、奇波GUID -> 驻扎建筑、以及 牧场(HomeRanchDataDic) 映射
local build_info = {}
local pet_to_build = {}
local used_build_ids = {}
local ranchs_list = {}
local pet_to_ranch = {}
if type(L_HomeStore) == "table" then
  local okCs, cs = pcall(function() return L_HomeStore:getCsHomeStore() end)
  if okCs and cs ~= nil then
    local okB, dict = pcall(function() return cs:GetBuildDatas() end)
    if okB and dict ~= nil then
      local okE, e = pcall(function() return dict:GetEnumerator() end)
      if okE and e ~= nil then
        while e:MoveNext() do
          local b = e.Current.Value
          local gid, bid, blk = 0, 0, 0
          pcall(function() gid = tonumber(b.guid) or 0 end)
          pcall(function() bid = tonumber(b.buildId) or 0 end)
          pcall(function() blk = tonumber(b.blockId) or 0 end)
          if gid > 0 then
            local info = { build_guid = gid, build_id = bid, block_id = blk }
            build_info[gid] = info
            if bid > 0 then used_build_ids[bid] = true end
            local okP, pg = pcall(function() return b.petGuid end)
            if okP and pg ~= nil and tostring(pg) ~= "0" then pet_to_build[tostring(pg)] = info end
            local okS, sl = pcall(function() return b.stationedPetGuidList end)
            if okS and sl ~= nil then
              local okC, cnt = pcall(function() return sl.Count end)
              if okC and type(cnt) == "number" and cnt > 0 then
                for si = 0, cnt - 1 do
                  local okI, spg = pcall(function() return sl[si] end)
                  if okI and spg ~= nil and tostring(spg) ~= "0" then pet_to_build[tostring(spg)] = info end
                end
              end
            end
          end
        end
        pcall(function() e:Dispose() end)
      end
    end
    -- 读取牧场数据 (HomeRanchDataDic)
    local okR, rdict = pcall(function() return cs.HomeRanchDataDic end)
    if okR and rdict ~= nil then
      local okRE, re = pcall(function() return rdict:GetEnumerator() end)
      if okRE and re ~= nil then
        while re:MoveNext() do
          local rkv = re.Current
          local rd = rkv.Value
          local blk = tonumber(rkv.Key) or 0
          local rlv = 0
          pcall(function() rlv = tonumber(rd.lv) or 0 end)
          local hguid = "0"
          local okH, hg = pcall(function() return rd.harvestPetGuid end)
          if okH and hg ~= nil and tostring(hg) ~= "0" then
            hguid = tostring(hg)
            pet_to_ranch[hguid] = { block_id = blk, role = "harvest", slot = 0 }
          end
          local ppets = {}
          local okPP, ppdict = pcall(function() return rd.productPets end)
          if okPP and ppdict ~= nil then
            local okPE, pe = pcall(function() return ppdict:GetEnumerator() end)
            if okPE and pe ~= nil then
              while pe:MoveNext() do
                local pkv = pe.Current
                local slot = tonumber(pkv.Key) or 0
                local pinfo = pkv.Value
                local pguid = "0"
                for _, fk in ipairs({ "petGuid", "pet_guid", "guid", "PetGuid" }) do
                  local okG, gv = pcall(function() return pinfo[fk] end)
                  if okG and gv ~= nil and tostring(gv) ~= "0" then pguid = tostring(gv); break end
                end
                if pguid ~= "0" then
                  ppets[#ppets + 1] = { slot = slot, pet_guid = pguid }
                  pet_to_ranch[pguid] = { block_id = blk, role = "product", slot = slot }
                end
              end
              pcall(function() pe:Dispose() end)
            end
          end
          table.sort(ppets, function(a, b) return a.slot < b.slot end)
          ranchs_list[#ranchs_list + 1] = { block_id = blk, lv = rlv, harvest_pet_guid = hguid, product_pets = ppets }
        end
        pcall(function() re:Dispose() end)
      end
    end
  end
end
table.sort(ranchs_list, function(a, b) return a.block_id < b.block_id end)

local box_count = 0
local box_limit = 30
local box_names = {}
local box_used = {}
local egg_count = 0
local pets = {}
local species_map = {}

if type(L_PetStore) == "table" then
  if type(L_PetStore.data) == "table" then
    box_count = tonumber(L_PetStore.data.petBoxNum) or 0
    box_limit = tonumber(L_PetStore.data.petBoxLimit) or 30
    if type(L_PetStore.data.petEggList) == "table" then
      for _ in pairs(L_PetStore.data.petEggList) do egg_count = egg_count + 1 end
    end
  end

  local custom_names = (type(L_PetStore.data) == "table" and type(L_PetStore.data.petBoxCustomNameList) == "table") and L_PetStore.data.petBoxCustomNameList or nil
  for bi = 1, box_count do
    local bname = nil
    if custom_names then
      local cn = custom_names[bi] or custom_names[tostring(bi)]
      if type(cn) == "string" and #cn > 0 then bname = cn end
    end
    if not bname then
      local okC, cn = pcall(function() return L_PetStore:getPetBoxCustomName(bi) end)
      if okC and type(cn) == "string" and #cn > 0 then bname = cn end
    end
    if not bname then
      local okN, n = pcall(function() return L_PetStore:getPetBoxDisplayName(bi) end)
      if okN and type(n) == "string" and #n > 0 then bname = n end
    end
    if not bname then
      local okN2, n2 = pcall(function() return L_PetStore:getPetBoxName(bi) end)
      if okN2 and type(n2) == "string" and #n2 > 0 then bname = n2 end
    end
    box_names[bi] = bname or ("奇波小屋" .. bi .. "号")
    box_used[bi] = 0
  end

  local okAll, petList = pcall(function() return L_PetStore:getPetList() end)
  if okAll and type(petList) == "table" then
    for _, p in pairs(petList) do
      if type(p) == "table" then
        local guid = tostring(p.guid or "")
        local pid = tonumber(p.petId or p.id) or 0
        local pname = tostring(p.pet_name or "")
        local lv = tonumber(p.lv or p.base_lv) or 0
        local rank = tonumber(p.rank) or 0
        local grade = tonumber(p.grade) or 0
        local box_raw = tonumber(p.box_id) or 0
        local box_idx = box_raw > 0 and math.floor(box_raw / 100) or 0
        local box_slot = box_raw > 0 and (box_raw % 100) or 0
        local box_name = (box_idx > 0 and box_names[box_idx]) or (box_idx > 0 and ("奇波小屋 " .. box_idx) or "")
        if box_idx > 0 then box_used[box_idx] = (box_used[box_idx] or 0) + 1 end

        local is_lock = p.is_lock == true
        local special_val = tonumber(p.special) or 0
        local color_val = tonumber(p.color) or 0
        local is_flash, is_color, is_special = false, false, false
        for _, arg in ipairs({ p.guid, p }) do
          if not is_flash then
            local okF, vf = pcall(function() return L_PetStore:getIsFlash(arg) end)
            if okF and vf == true then is_flash = true end
          end
          if not is_color then
            local okC, vc = pcall(function() return L_PetStore:getIsColor(arg) end)
            if okC and vc == true then is_color = true end
          end
          if not is_special then
            local okS, vs = pcall(function() return L_PetStore:getIsSpecial(arg) end)
            if okS and vs == true then is_special = true end
          end
        end
        if not is_flash and (special_val == 2 or special_val == 3) then is_flash = true end
        if not is_color and (color_val > 0 or special_val == 1 or special_val == 3) then is_color = true end
        if not is_special and (special_val > 0 or color_val > 0 or is_flash or is_color) then is_special = true end

        local work_guid, work_build_id, work_block_id = 0, 0, 0
        local bi = pet_to_build[guid]
        if bi then
          work_guid = bi.build_guid or 0
          work_build_id = bi.build_id or 0
          work_block_id = bi.block_id or 0
        else
          local okW, wg = pcall(function() return L_PetStore:getWorkBuildingGuid(p.guid) end)
          if not okW or type(wg) ~= "number" or wg == 0 then
            okW, wg = pcall(function() return L_PetStore:getWorkBuildingGuid(p) end)
          end
          if okW and type(wg) == "number" and wg > 0 then
            work_guid = wg
            local bi2 = build_info[work_guid]
            if bi2 then work_build_id = bi2.build_id or 0; work_block_id = bi2.block_id or 0 end
          end
        end

        local comp_raw = type(p.comprehension) == "table" and p.comprehension or nil
        if not comp_raw then
          local okCmp, cv = pcall(function() return L_PetStore:getPetComprehension(p) end)
          if okCmp and type(cv) == "table" then comp_raw = cv end
        end
        local six_lv = nil
        local okSL, slv = pcall(function() return L_PetStore:getPetComprehensionSixDimLevel(p) end)
        if okSL and slv ~= nil then six_lv = slv end

        local labor_info = type(p.laborInfoList) == "table" and p.laborInfoList or nil
        if not labor_info then
          local okLb, lbv = pcall(function() return L_PetStore:getPetLaborInfoList(p) end)
          if okLb and type(lbv) == "table" then labor_info = lbv end
        end
        local genes = type(p.gene_infos) == "table" and p.gene_infos or nil
        local talent_ids = type(p.talent_id) == "table" and p.talent_id or nil
        if not talent_ids then
          local okTl, tlv = pcall(function() return L_PetStore:getPetTalentIdList(p) end)
          if okTl and type(tlv) == "table" then talent_ids = tlv end
        end
        local feature_id = tonumber(p.feature) or 0
        local pet_talent_id = tonumber(p.petTalentId) or 0
        local panel_attrs = nil
        local function extract_nonzero_map(tbl)
          if type(tbl) ~= "table" then return nil end
          local m, ok_any = {}, false
          for _, aid in ipairs({ 1, 3, 5, 7, 229, 230 }) do
            local v = tbl[aid] or tbl[tostring(aid)]
            if type(v) == "number" and v > 0 then m[tostring(aid)] = v; ok_any = true end
          end
          return ok_any and m or nil
        end
        for _, fn_name in ipairs({ "getPetPropertyMap", "getPetProperty", "getPetProperty_New", "getPetOriginalProperty_New" }) do
          if not panel_attrs and type(L_PetStore[fn_name]) == "function" then
            local ok1, r1 = pcall(L_PetStore[fn_name], L_PetStore, p)
            panel_attrs = ok1 and extract_nonzero_map(r1) or nil
            if not panel_attrs and p.guid then
              local ok2, r2 = pcall(L_PetStore[fn_name], L_PetStore, p.guid)
              panel_attrs = ok2 and extract_nonzero_map(r2) or nil
            end
          end
        end
        if not panel_attrs then
          local tmp, ok_any = {}, false
          for _, aid in ipairs({ 1, 3, 5, 7, 229, 230 }) do
            local okV, val = pcall(function() return L_PetStore:getPetAttFinalValue(p.guid, aid) end)
            if not okV or type(val) ~= "number" or val <= 0 then
              okV, val = pcall(function() return L_PetStore:getPetAttFinalValue(p, aid) end)
            end
            if okV and type(val) == "number" and val > 0 then tmp[tostring(aid)] = val; ok_any = true end
          end
          if ok_any then panel_attrs = tmp end
        end

        local skills = nil
        if type(p.skills) == "table" and next(p.skills) ~= nil then
          skills = p.skills
        elseif type(p.skillSlotInfo) == "table" and next(p.skillSlotInfo) ~= nil then
          skills = p.skillSlotInfo
        else
          local okSk, sk = pcall(function() return L_PetStore:getPetSkills(p.guid) end)
          if not okSk or type(sk) ~= "table" then okSk, sk = pcall(function() return L_PetStore:getPetSkills(p) end) end
          if okSk and type(sk) == "table" then skills = sk end
        end

        local ri = pet_to_ranch[guid]
        local ranch_block_id = ri and ri.block_id or 0
        local ranch_role = ri and ri.role or ""
        local ranch_slot = ri and ri.slot or 0

        pets[#pets + 1] = {
          guid = guid,
          pet_id = pid,
          name = pname,
          lv = lv,
          rank = rank,
          grade = grade,
          special = special_val,
          color = color_val,
          is_flash = is_flash,
          is_color = is_color,
          is_special = is_special,
          is_lock = is_lock,
          box_index = box_idx,
          box_name = box_name,
          box_slot = box_slot,
          work_build_guid = work_guid,
          work_build_id = work_build_id,
          work_block_id = work_block_id,
          ranch_block_id = ranch_block_id,
          ranch_role = ranch_role,
          ranch_slot = ranch_slot,
          comprehension = comp_raw,
          six_dim_level = six_lv,
          panel_attrs = panel_attrs,
          labor_info = labor_info,
          talent_ids = talent_ids,
          pet_talent_id = pet_talent_id,
          feature_id = feature_id,
          skills = skills,
          genes = genes
        }

        if pid > 0 then
          local sp = species_map[pid]
          if not sp then
            sp = { pet_id = pid, name = pname, count = 0, flash_count = 0, color_count = 0, special_count = 0, box_set = {} }
            species_map[pid] = sp
          end
          sp.count = sp.count + 1
          if is_flash then sp.flash_count = sp.flash_count + 1 end
          if is_color then sp.color_count = sp.color_count + 1 end
          if is_special then sp.special_count = sp.special_count + 1 end
          if box_idx > 0 then sp.box_set[box_idx] = true end
        end
      end
    end
  end
end

table.sort(pets, function(a, b)
  if a.box_index ~= b.box_index then return a.box_index < b.box_index end
  if a.box_slot ~= b.box_slot then return a.box_slot < b.box_slot end
  return a.pet_id < b.pet_id
end)

local species = {}
for _, sp in pairs(species_map) do species[#species + 1] = sp end
table.sort(species, function(a, b)
  if a.count ~= b.count then return a.count > b.count end
  return a.pet_id < b.pet_id
end)

local six_dim_names = {}
local labor_names = {}
local gene_names = {}
local gene_desc = {}
local home_talents = {}
local skill_info = {}
local feature_names = {}
local talent_grade_names = {}
local build_names = {}

-- 收集用到的 laborId、gene_id、talent_id、skill_id、feature_id、pet_talent_id
local used_labors = {}
local used_genes = {}
local used_talents = {}
local used_skills = {}
local used_features = {}
local used_grades = {}
for i = 1, #pets do
  local p = pets[i]
  if type(p.labor_info) == "table" then
    for _, lb in pairs(p.labor_info) do
      if type(lb) == "table" and tonumber(lb.laborId) then used_labors[tonumber(lb.laborId)] = true end
    end
  end
  if type(p.genes) == "table" then
    for _, gn in pairs(p.genes) do
      if type(gn) == "table" and tonumber(gn.gene_id) then used_genes[tonumber(gn.gene_id)] = true end
    end
  end
  if type(p.talent_ids) == "table" then
    for _, tid in pairs(p.talent_ids) do
      if tonumber(tid) and tonumber(tid) > 0 then used_talents[tonumber(tid)] = true end
    end
  end
  if type(p.skills) == "table" then
    for _, sk in pairs(p.skills) do
      if type(sk) == "number" and sk > 0 then
        used_skills[sk] = true
      elseif type(sk) == "table" then
        local sid = tonumber(sk.skill_id or sk.skillId or sk.id) or 0
        if sid > 0 then used_skills[sid] = true end
      end
    end
  end
  if p.feature_id and p.feature_id > 0 then used_features[p.feature_id] = true end
  if p.pet_talent_id and p.pet_talent_id > 0 then used_grades[p.pet_talent_id] = true end
end

if type(L_GameTpl) == "table" then
  local okB, btpl = pcall(function() return L_GameTpl:getBattleInfoTpl() end)
  if okB and btpl then
    for _, aid in ipairs({ 1, 3, 5, 7, 229, 230 }) do
      local okR, row = pcall(function() return btpl:getTplById(aid) end)
      if okR and row then
        local okN, nm = pcall(function() return btpl:getName(row) end)
        if okN and type(nm) == "string" and #nm > 0 then six_dim_names[tostring(aid)] = nm end
      end
    end
  end
  -- 自动查找 HomeLaborType 配表获取家园劳作中文名
  local laborTpl = nil
  for _, mname in ipairs({ "getHomeLaborTypeTpl", "getHomeLaborTpl", "getLaborTypeTpl", "getPetLaborTpl" }) do
    if type(L_GameTpl[mname]) == "function" then
      local okL, t = pcall(function() return L_GameTpl[mname](L_GameTpl) end)
      if okL and t then laborTpl = t; break end
    end
  end
  if laborTpl then
    for lid in pairs(used_labors) do
      local okR, row = pcall(function() return laborTpl:getTplById(lid) end)
      if okR and row then
        for _, fn in ipairs({ "getLaborName", "getName", "getTitle" }) do
          if type(laborTpl[fn]) == "function" then
            local okN, nm = pcall(function() return laborTpl[fn](laborTpl, row) end)
            if okN and type(nm) == "string" and #nm > 0 then labor_names[tostring(lid)] = nm; break end
          end
        end
      end
    end
  end
end

-- 查询基因中文名
if type(L_PetStore) == "table" then
  for gid in pairs(used_genes) do
    local okG, nm = pcall(function() return L_PetStore:getGeneDisplayName(gid) end)
    if okG and type(nm) == "string" and #nm > 0 then
      gene_names[tostring(gid)] = nm
    end
  end
end
if next(gene_names) == nil and type(L_GameTpl) == "table" then
  for _, mname in ipairs({ "getPetDna", "getPetDnaTpl", "getPetGeneTpl", "getGeneTpl" }) do
    if type(L_GameTpl[mname]) == "function" then
      local okT, gtpl = pcall(function() return L_GameTpl[mname](L_GameTpl) end)
      if okT and gtpl then
        for gid in pairs(used_genes) do
          local okR, row = pcall(function() return gtpl:getTplById(gid) end)
          if okR and row then
            local okN, nm = pcall(function() return gtpl:getName(row) end)
            if okN and type(nm) == "string" and #nm > 0 then gene_names[tostring(gid)] = nm end
          end
        end
        break
      end
    end
  end
end

-- 自动从 L_GameTpl 中发现能查到样本 ID 的配表并读取中文名/描述
local function find_tpl_for_id(sample_id)
  if not sample_id or type(L_GameTpl) ~= "table" then return nil, nil end
  local mt = getmetatable(L_GameTpl)
  local sources = { L_GameTpl }
  if type(mt) == "table" and type(mt.__index) == "table" then sources[#sources + 1] = mt.__index end
  for _, src in ipairs(sources) do
    for k, fn in pairs(src) do
      if type(k) == "string" and type(fn) == "function" and k:sub(1, 3) == "get" and k:sub(-3) == "Tpl" then
        local kl = k:lower()
        if kl:find("talent") or kl:find("buff") or kl:find("skill") or kl:find("home") or kl:find("pet") or kl:find("gene") or kl:find("dna") or kl:find("labor") then
          local okT, tpl = pcall(fn, L_GameTpl)
          if okT and type(tpl) == "table" and type(tpl.getTplById) == "function" then
            local okR, row = pcall(tpl.getTplById, tpl, sample_id)
            if okR and row ~= nil then return tpl, k end
          end
        end
      end
    end
  end
  return nil, nil
end

local function read_tpl_text(tpl, row, fn_list)
  for _, fn in ipairs(fn_list) do
    if type(tpl[fn]) == "function" then
      local ok, v = pcall(tpl[fn], tpl, row)
      if ok and type(v) == "string" and #v > 0 then return v end
    end
  end
  return ""
end

local sample_talent_id = next(used_talents)
local talentTpl = find_tpl_for_id(sample_talent_id)
if talentTpl then
  for tid in pairs(used_talents) do
    local okR, row = pcall(talentTpl.getTplById, talentTpl, tid)
    if okR and row ~= nil then
      local tname = read_tpl_text(talentTpl, row, { "getTalentName", "getName", "getBuffName", "getSkillName", "getTitle" })
      local tdesc = read_tpl_text(talentTpl, row, { "getTalentDescription", "getBuffDescription", "getSkillDescription", "getDesc", "getDescription", "getBuffDes", "getDes" })
      local tlv = 0
      for _, fn in ipairs({ "getTalentLevel", "getLevel", "getBuffLevel", "getSkillLevel" }) do
        if type(talentTpl[fn]) == "function" then
          local okL, lv = pcall(talentTpl[fn], talentTpl, row)
          if okL and type(lv) == "number" then tlv = lv; break end
        end
      end
      home_talents[tostring(tid)] = { name = tname, desc = tdesc, level = tlv }
    end
  end
end

-- 技能名称、描述与冷却 (skillTpl + skillLevelTpl)
local sample_skill_id = next(used_skills)
local skillTpl = find_tpl_for_id(sample_skill_id)
local skillLvTpl = nil
if type(L_GameTpl) == "table" and type(L_GameTpl.getSkillLevelTpl) == "function" then
  local okSL, t = pcall(function() return L_GameTpl:getSkillLevelTpl() end)
  if okSL and type(t) == "table" then skillLvTpl = t end
end

local function lookup_skill_desc_cd(sid, slv)
  if not skillLvTpl then return "", 0 end
  local okR, lrow = pcall(function() return skillLvTpl:getTplById(sid, slv or 1) end)
  if (not okR or not lrow) then
    okR, lrow = pcall(function() return skillLvTpl:getTplById(sid) end)
  end
  if not okR or not lrow then return "", 0 end
  local desc = read_tpl_text(skillLvTpl, lrow, { "getSkillDescribe", "getSkillDesc", "getDescribe", "getDesc", "getDescription", "getDes" })
  local cd = 0
  for _, fn in ipairs({ "getCd", "getCoolDown", "getSkillCd", "getCooldown" }) do
    if type(skillLvTpl[fn]) == "function" then
      local okC, cv = pcall(skillLvTpl[fn], skillLvTpl, lrow)
      if okC and type(cv) == "number" then cd = cv; break end
    end
  end
  if cd == 0 and type(lrow) == "table" then
    cd = tonumber(lrow.cd or lrow.coolDown or lrow.skillCd) or 0
  end
  return desc, cd
end

if skillTpl then
  for sid in pairs(used_skills) do
    local okR, row = pcall(skillTpl.getTplById, skillTpl, sid)
    if okR and row ~= nil then
      local sname = read_tpl_text(skillTpl, row, { "getName", "getSkillName", "getTitle" })
      local sdesc, scd = lookup_skill_desc_cd(sid, 1)
      local elem = type(row) == "table" and row.skillElement or nil
      skill_info[tostring(sid)] = { name = sname, desc = sdesc, cd = scd, element = elem }
    end
  end
end

-- 基因中文名、品质、评分与效果描述（通过 geneTpl:getSkill -> skillLevelTpl 查效果文案）
local sample_gene_id = next(used_genes)
local geneTpl = find_tpl_for_id(sample_gene_id)
if geneTpl then
  for gid in pairs(used_genes) do
    local okR, row = pcall(geneTpl.getTplById, geneTpl, gid)
    if okR and row ~= nil then
      if not gene_names[tostring(gid)] then
        local nm = read_tpl_text(geneTpl, row, { "getName", "getGeneName", "getTitle" })
        if #nm > 0 then gene_names[tostring(gid)] = nm end
      end
      local gdesc = ""
      if type(geneTpl.getSkill) == "function" then
        local okSk, gsid = pcall(geneTpl.getSkill, geneTpl, row)
        if okSk and type(gsid) == "number" and gsid > 0 then
          gdesc = lookup_skill_desc_cd(gsid, 1)
        end
      end
      local rarity = type(row) == "table" and tonumber(row.rarity) or 0
      local score = type(row) == "table" and tonumber(row.gradeScore) or 0
      local gtype = type(row) == "table" and tonumber(row.type) or 0
      gene_desc[tostring(gid)] = { desc = gdesc, rarity = rarity or 0, score = score or 0, type = gtype or 0 }
    end
  end
end

-- 奇波特性字典 (feature_id -> featTpl:getFeature)
local featTpl, gradeTpl = nil, nil
if type(L_GameTpl) == "table" then
  for _, mname in ipairs({ "getPetFeatureTpl", "getFeatureTpl", "getPetPersonalityTpl" }) do
    if type(L_GameTpl[mname]) == "function" then
      local okT, t = pcall(function() return L_GameTpl[mname](L_GameTpl) end)
      if okT and t then featTpl = t; break end
    end
  end
  if featTpl then
    for fid in pairs(used_features) do
      local okR, row = pcall(featTpl.getTplById, featTpl, fid)
      if okR and row ~= nil then
        local fnm = read_tpl_text(featTpl, row, { "getFeature", "getFeatureName", "getTitle" })
        feature_names[tostring(fid)] = { name = fnm }
      end
    end
  end

  -- 综合资质档位字典 (pet_talent_id 1~6 -> row.name + row.grade)
  for _, mname in ipairs({ "getPetTalentGradeTpl", "getPetGradeTpl", "getPetTalentTpl" }) do
    if type(L_GameTpl[mname]) == "function" then
      local okT, t = pcall(function() return L_GameTpl[mname](L_GameTpl) end)
      if okT and t then gradeTpl = t; break end
    end
  end
  if gradeTpl then
    for gid in pairs(used_grades) do
      local okR, row = pcall(gradeTpl.getTplById, gradeTpl, gid)
      if okR and type(row) == "table" then
        local gnm = tostring(row.name or "")
        talent_grade_names[tostring(gid)] = { name = gnm, range = row.grade }
      end
    end
  end

  -- 家园建筑名称字典 (build_id)
  local bldTpl = nil
  for _, mname in ipairs({ "getHomeBuildingTpl", "getHomeBuildTpl" }) do
    if type(L_GameTpl[mname]) == "function" then
      local okT, t = pcall(function() return L_GameTpl[mname](L_GameTpl) end)
      if okT and t then bldTpl = t; break end
    end
  end
  if bldTpl then
    for bid in pairs(used_build_ids) do
      local okR, row = pcall(bldTpl.getTplById, bldTpl, bid)
      if okR and row ~= nil then
        local bnm = read_tpl_text(bldTpl, row, { "getName", "getBuildName", "getBuildingName", "getTitle" })
        if #bnm > 0 then build_names[tostring(bid)] = bnm end
      end
    end
  end
end

local out = {}
out[#out + 1] = "{"
out[#out + 1] = '  "schema": 2,'
out[#out + 1] = '  "six_dim_names": ' .. json_val(six_dim_names) .. ','
out[#out + 1] = '  "labor_names": ' .. json_val(labor_names) .. ','
out[#out + 1] = '  "home_talents": ' .. json_val(home_talents) .. ','
out[#out + 1] = '  "skill_info": ' .. json_val(skill_info) .. ','
out[#out + 1] = '  "gene_names": ' .. json_val(gene_names) .. ','
out[#out + 1] = '  "gene_desc": ' .. json_val(gene_desc) .. ','
out[#out + 1] = '  "feature_names": ' .. json_val(feature_names) .. ','
out[#out + 1] = '  "talent_grade_names": ' .. json_val(talent_grade_names) .. ','
out[#out + 1] = '  "build_names": ' .. json_val(build_names) .. ','
out[#out + 1] = '  "ranchs": ' .. json_val(ranchs_list) .. ','
out[#out + 1] = '  "total_pets": ' .. #pets .. ','
out[#out + 1] = '  "unique_species": ' .. #species .. ','
out[#out + 1] = '  "box_count": ' .. box_count .. ','
out[#out + 1] = '  "box_limit": ' .. box_limit .. ','
out[#out + 1] = '  "egg_count": ' .. egg_count .. ','

out[#out + 1] = '  "boxes": ['
for bi = 1, box_count do
  local comma = (bi < box_count) and "," or ""
  out[#out + 1] = string.format(
    '    {"index": %d, "name": %s, "count": %d, "limit": %d}%s',
    bi, json_str(box_names[bi] or ("奇波小屋 " .. bi)), box_used[bi] or 0, box_limit, comma
  )
end
out[#out + 1] = "  ],"

out[#out + 1] = '  "species_counts": ['
for i = 1, #species do
  local sp = species[i]
  local bl = {}
  for bi in pairs(sp.box_set) do bl[#bl + 1] = bi end
  table.sort(bl)
  local bstr = {}
  for j = 1, #bl do bstr[#bstr + 1] = tostring(bl[j]) end
  local comma = (i < #species) and "," or ""
  out[#out + 1] = string.format(
    '    {"pet_id": %d, "name": %s, "count": %d, "flash_count": %d, "color_count": %d, "special_count": %d, "boxes": [%s]}%s',
    sp.pet_id, json_str(sp.name), sp.count, sp.flash_count, sp.color_count, sp.special_count, table.concat(bstr, ", "), comma
  )
end
out[#out + 1] = "  ],"

out[#out + 1] = '  "pets": ['
for i = 1, #pets do
  local p = pets[i]
  local comma = (i < #pets) and "," or ""
  out[#out + 1] = string.format(
    '    {"guid": %s, "pet_id": %d, "name": %s, "lv": %d, "rank": %d, "grade": %d, "special": %d, "color": %d, "is_flash": %s, "is_color": %s, "is_special": %s, "is_lock": %s, "box_index": %d, "box_name": %s, "box_slot": %d, "work_build_guid": %d, "work_build_id": %d, "work_block_id": %d, "ranch_block_id": %d, "ranch_role": %s, "ranch_slot": %d, "comprehension": %s, "six_dim_level": %s, "panel_attrs": %s, "labor_info": %s, "talent_ids": %s, "pet_talent_id": %d, "feature_id": %d, "skills": %s, "genes": %s}%s',
    json_str(p.guid), p.pet_id, json_str(p.name), p.lv, p.rank, p.grade, p.special, p.color,
    p.is_flash and "true" or "false", p.is_color and "true" or "false", p.is_special and "true" or "false", p.is_lock and "true" or "false",
    p.box_index, json_str(p.box_name), p.box_slot, p.work_build_guid, p.work_build_id, p.work_block_id,
    p.ranch_block_id, json_str(p.ranch_role), p.ranch_slot,
    json_val(p.comprehension), json_val(p.six_dim_level), json_val(p.panel_attrs), json_val(p.labor_info),
    json_val(p.talent_ids), p.pet_talent_id, p.feature_id, json_val(p.skills), json_val(p.genes), comma
  )
end
out[#out + 1] = "  ]"
out[#out + 1] = "}"

return table.concat(out, "\n") .. "\n"
]]

function mod.on_start(ctx)
  step = 0
  elapsed = 0
  last_summary = ""
  last_inv = nil
  last_pet = nil
  export_count = 0
  ctx.report("waiting_world", "等待进入大世界自动导出背包、种子仓与奇波数据...")
end

function mod.on_tick(ctx, dt)
  if not ctx.world_ready() then return end

  local auto_on = ctx.setting("auto_refresh", true)
  local interval = ctx.setting("refresh_sec", 10)
  if type(interval) ~= "number" or interval < 5 then interval = 10 end

  if step >= 2 then
    if not auto_on then return end
    elapsed = elapsed + math.min(dt or 0, 1)
    if elapsed < interval then return end
    elapsed = 0
    step = 0
  end

  local g = ctx.game
  local lm = g.find("Lens.Framework.Managers", "LuaManager")
  if not lm then
    ctx.report("failed", "未找到 LuaManager")
    step = 2
    return
  end

  local ok_started, started = pcall(g.invoke, lm, "IsLuaStarted", {})
  if not ok_started or not started then return end

  if step == 0 then
    local ok, arr = pcall(g.invoke, lm, "DoString", { "System.String" }, XLUA_EXPORT)
    if not ok or not arr then
      ctx.report("failed", "背包导出失败: " .. tostring(arr))
      step = 2
      return
    end
    local ok_val, res = pcall(g.invoke, arr, "GetValue", { "System.Int32" }, 0)
    if not ok_val or type(res) ~= "string" or #res == 0 then
      ctx.report("failed", "读取背包结果失败: " .. tostring(res))
      step = 2
      return
    end
    if res ~= last_inv then
      ctx.write_state("inventory.json", res)
      last_inv = res
    end
    local item_cnt = res:match('"item_count":%s*(%d+)') or "?"
    local sw_cnt = res:match('"seed_warehouse_count":%s*(%d+)') or "?"
    last_summary = "道具 " .. item_cnt .. " 种（种子仓 " .. sw_cnt .. "）"
    step = 1
    return
  end

  if step == 1 then
    local ok, arr = pcall(g.invoke, lm, "DoString", { "System.String" }, XLUA_PET_EXPORT)
    if ok and arr then
      local ok_val, res = pcall(g.invoke, arr, "GetValue", { "System.Int32" }, 0)
      if ok_val and type(res) == "string" and #res > 0 then
        local changed = (res ~= last_pet)
        if changed then
          ctx.write_state("pets.json", res)
          last_pet = res
          export_count = export_count + 1
        end
        local pet_cnt = res:match('"total_pets":%s*(%d+)') or "?"
        local sp_cnt = res:match('"unique_species":%s*(%d+)') or "?"
        local mode_tip = auto_on and (" · 每 " .. interval .. "s 自动同步") or " · 仅单次导出"
        ctx.report("active", last_summary .. " · 奇波 " .. pet_cnt .. " 只（" .. sp_cnt .. " 种）" .. mode_tip)
        if changed then
          ctx.log("synced #" .. export_count .. " " .. last_summary .. " pets=" .. pet_cnt)
        end
        step = 2
        return
      end
    end
    ctx.report("active", last_summary .. "（奇波导出失败）")
    step = 2
  end
end

function mod.on_stop(ctx)
  step = 2
  return true
end

return mod
