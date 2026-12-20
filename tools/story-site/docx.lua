-- Keeps what pandoc's plain writer drops from a Word document: which paragraphs are headings, and the title page.

local function heading(level, inlines)
  inlines:insert(1, pandoc.Space())
  inlines:insert(1, pandoc.Str(string.rep("#", level)))
  return pandoc.Para(inlines)
end

function Header(header)
  return heading(header.level, header.content)
end

function Pandoc(document)
  local above = pandoc.List()
  for _, key in ipairs({ "title", "subtitle", "author", "date", "abstract" }) do
    local value = document.meta[key]
    if value then
      local kind = pandoc.utils.type(value)
      if kind == "Blocks" then
        above:extend(value)
      else
        for _, inlines in ipairs(kind == "List" and value or { value }) do
          inlines = pandoc.Inlines(inlines)
          above:insert(key == "title" and heading(1, inlines) or pandoc.Para(inlines))
        end
      end
    end
  end
  above:extend(document.blocks)
  document.blocks = above
  return document
end
