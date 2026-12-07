using Dassie.Syntax.Helpers;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Web;
using static Dassie.Helpers.TreeExportHelper;

namespace Dassie.Debugging;

/// <summary>
/// Additional information displayed alongside a tree exported by <see cref="TreeHtmlGenerator"/>.
/// </summary>
/// <param name="Title">The kind of tree being displayed, e.g. "Syntax tree".</param>
/// <param name="SourceFile">The path of the file the tree was generated from.</param>
/// <param name="Properties">Arbitrary key-value pairs displayed in the page header.</param>
/// <param name="Timestamp">The time the tree was generated. If <see langword="null"/>, the current time is used.</param>
/// <param name="InitialDepth">The number of tree levels that are expanded when the page is opened.</param>
internal sealed record TreeHtmlMetadata(
    string Title = null,
    string SourceFile = null,
    IReadOnlyList<KeyValuePair<string, string>> Properties = null,
    DateTimeOffset? Timestamp = null,
    int InitialDepth = 3);

/// <summary>
/// Generates self-contained, interactive HTML pages for viewing trees.
/// </summary>
internal static class TreeHtmlGenerator
{
    private static readonly Node EmptyNode = new("<empty>", [], [], NodeStyle.Special);

    /// <summary>
    /// A node of the flattened tree, in pre-order.
    /// </summary>
    private readonly record struct FlatNode(int Parent, Node Node, string Edge);

    /// <summary>
    /// Generates an interactive HTML page displaying the specified tree.
    /// </summary>
    /// <param name="root">The root node of the tree.</param>
    /// <param name="metadata">Additional information to display in the page header.</param>
    /// <returns>A <see cref="string"/> containing a complete, self-contained HTML document.</returns>
    public static string Generate(Node root, TreeHtmlMetadata metadata = null)
    {
        ArgumentNullException.ThrowIfNull(root);
        metadata ??= new();

        List<FlatNode> nodes = Flatten(root);

        string kind = string.IsNullOrWhiteSpace(metadata.Title) ? "Tree" : metadata.Title;
        string heading = string.IsNullOrWhiteSpace(metadata.SourceFile)
            ? kind
            : $"{Path.GetFileName(metadata.SourceFile)} · {kind}";

        StringBuilder sb = new();
        sb.Append("<!doctype html>\n<html lang=\"en\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">");
        sb.Append($"<title>{Encode(heading)}</title>\n");
        sb.Append(Style);
        sb.Append("</head><body><header>");
        sb.Append($"<h1>{Encode(heading)}</h1>");
        AppendInfo(sb, metadata, nodes.Count);
        sb.Append(Toolbar);
        sb.Append("</header><main><div id=\"tree\"></div></main>\n");

        sb.Append("<script type=\"application/json\" id=\"data\">");
        sb.Append(SerializeNodes(nodes, Math.Max(0, metadata.InitialDepth)));
        sb.Append("</script>\n");

        sb.Append(Script);
        sb.Append("</body></html>\n");
        return sb.ToString();
    }

    private static void AppendInfo(StringBuilder sb, TreeHtmlMetadata metadata, int nodeCount)
    {
        List<string> parts =
        [
            nodeCount.ToString("N0", CultureInfo.InvariantCulture) + " nodes",
            Math.Max(0, nodeCount - 1).ToString("N0", CultureInfo.InvariantCulture) + " edges"
        ];

        if (!string.IsNullOrWhiteSpace(metadata.SourceFile))
        {
            string fullPath = metadata.SourceFile;
            try { fullPath = Path.GetFullPath(metadata.SourceFile); } catch { }
            parts.Add($"<span class=\"mono\">{Encode(fullPath)}</span>");
        }

        parts.Add($"generated {Encode((metadata.Timestamp ?? DateTimeOffset.Now).ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture))}");
        sb.Append($"<p>{string.Join(" · ", parts)}</p>");

        if (metadata.Properties is { Count: > 0 })
        {
            sb.Append("<p class=\"props\">");
            sb.Append(string.Join(" · ", metadata.Properties.Select(p => $"<span>{Encode(p.Key)}: <span class=\"mono\">{Encode(p.Value)}</span></span>")));
            sb.Append("</p>");
        }
    }

    private static List<FlatNode> Flatten(Node root)
    {
        List<FlatNode> result = [];
        Stack<FlatNode> stack = new();
        stack.Push(new(-1, root, ""));

        while (stack.Count > 0)
        {
            FlatNode current = stack.Pop();
            int index = result.Count;
            result.Add(current);

            List<FlatNode> children = [];

            foreach ((string label, IReadOnlyList<Node> childNodes) in current.Node.Children ?? [])
            {
                if (childNodes == null || childNodes.Count == 0)
                    children.Add(new(index, EmptyNode, label));
                else if (childNodes.Count == 1)
                    children.Add(new(index, childNodes[0] ?? EmptyNode, label));
                else
                {
                    Node group = new(label, [], childNodes.Select((c, i) => ($"[{i + 1}]", (IReadOnlyList<Node>)[c ?? EmptyNode])), NodeStyle.Synthetic);
                    children.Add(new(index, group, label));
                }
            }

            // Push in reverse so children are emitted in their original order
            for (int i = children.Count - 1; i >= 0; i--)
                stack.Push(children[i]);
        }

        return result;
    }

    private static string FormatLabel(string value)
    {
        if (string.IsNullOrEmpty(value))
            return value ?? "";

        string escaped = StringHelpers.EscapeString(value);
        if (value.Length >= 2 && value.StartsWith('"') && value.EndsWith('"'))
            escaped = $"\"{escaped[2..^2]}\"";

        return escaped;
    }

    private static string KindOf(NodeStyle style) => style switch
    {
        NodeStyle.Terminal => "terminal",
        NodeStyle.Synthetic => "synthetic",
        NodeStyle.Special => "special",
        _ => "regular"
    };

    private static string SerializeNodes(List<FlatNode> nodes, int initialDepth)
    {
        using MemoryStream ms = new();
        using (Utf8JsonWriter writer = new(ms))
        {
            writer.WriteStartObject();
            writer.WriteNumber("depth", initialDepth);
            writer.WriteStartArray("nodes");

            foreach (FlatNode node in nodes)
            {
                writer.WriteStartObject();
                writer.WriteNumber("p", node.Parent);
                writer.WriteString("k", KindOf(node.Node.Style));
                writer.WriteString("l", FormatLabel(node.Node.Value));

                if (!string.IsNullOrEmpty(node.Edge))
                    writer.WriteString("e", node.Edge);

                if (node.Node.Data is { Count: > 0 })
                {
                    writer.WriteStartArray("d");
                    foreach (string d in node.Node.Data)
                        writer.WriteStringValue(d ?? "");
                    writer.WriteEndArray();
                }

                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(ms.ToArray());
    }

    private static string Encode(string value) => HttpUtility.HtmlEncode(value);

    private const string Style = """
        <style>
        :root{color-scheme:light dark;--bg:#f8fafc;--panel:#fff;--fg:#172334;--muted:#607085;--line:#cbd5e1;--regular:#eaf1ff;--terminal:#e7f6ec;--synthetic:#fff2cf;--special:#f2f3f5;--accent:#245bb8}
        @media(prefers-color-scheme:dark){:root{--bg:#151a22;--panel:#1d2633;--fg:#e4eaf3;--muted:#a5b3c5;--line:#3a495b;--regular:#24395b;--terminal:#213e34;--synthetic:#4b3b20;--special:#303744;--accent:#a5c4ff}}
        *{box-sizing:border-box}
        body{margin:0;background:var(--bg);color:var(--fg);font:14px/1.5 system-ui,sans-serif}
        header{position:sticky;top:0;z-index:2;background:var(--panel);border-bottom:1px solid var(--line);padding:14px 20px}
        h1{font-size:20px;margin:0}
        p{margin:4px 0;color:var(--muted)}
        .mono{font-family:ui-monospace,monospace;font-size:12px}
        .props .mono{color:var(--fg)}
        .toolbar{display:flex;flex-wrap:wrap;gap:8px;align-items:center;margin-top:12px}
        input[type=search]{flex:1;min-width:190px;max-width:440px}
        button,input[type=search]{font:inherit;background:var(--panel);color:var(--fg);border:1px solid var(--line);border-radius:6px;padding:7px 10px}
        button{cursor:pointer}
        button:hover{border-color:var(--accent)}
        button:focus-visible,summary:focus-visible{outline:2px solid var(--accent)}
        main{padding:18px 22px 50px;overflow:auto}
        #tree{width:max-content;min-width:100%}
        details{margin:0}
        details>summary{cursor:pointer;list-style:none}
        summary::-webkit-details-marker{display:none}
        .entry{display:flex;align-items:center;gap:6px;min-height:29px;white-space:pre}
        .twisty{width:16px;text-align:center;color:var(--muted);flex-shrink:0}
        details>summary .twisty:before{content:'▸'}
        details[open]>summary .twisty:before{content:'▾'}
        .branch{margin-left:7px;padding-left:17px;border-left:1px solid var(--line)}
        .edge{color:var(--muted);font:12px ui-monospace,monospace}
        .node{font:13px ui-monospace,monospace;border:1px solid var(--line);padding:2px 6px;border-radius:4px;background:var(--regular);cursor:pointer}
        .terminal{background:var(--terminal);border-radius:12px}
        .synthetic{background:var(--synthetic);border-style:dashed}
        .special{background:var(--special);border-style:dotted;font-style:italic;color:var(--muted)}
        .data{font:12px ui-monospace,monospace;color:var(--fg);border:1px solid var(--line);border-radius:4px;padding:0 5px}
        .id,.count{color:var(--muted);font-size:11px}
        body.hide-special .special-entry{display:none}
        .selected{outline:2px solid var(--accent);outline-offset:2px}
        .results{margin-top:10px;max-height:200px;overflow:auto;border-top:1px solid var(--line);padding-top:7px}
        .results button{display:block;text-align:left;width:100%;border:0;padding:4px 6px;white-space:pre}
        .results[hidden]{display:none}
        .legend{display:flex;gap:8px;flex-wrap:wrap;margin-top:9px}
        .legend .node{font-size:11px;cursor:default}
        label{white-space:nowrap}
        #path{font:12px ui-monospace,monospace;overflow-wrap:anywhere;margin-top:8px;color:var(--muted)}
        </style>
        """;

    private const string Toolbar = """
        <div class="toolbar"><input id="search" type="search" placeholder="Find node, terminal, edge, data or ID… (press /)" aria-label="Search tree"><button id="expand">Expand all</button><button id="collapse">Collapse all</button><button id="reset">Overview</button><label><input id="hide" type="checkbox"> Hide special nodes</label></div><div class="legend"><span class="node">Node</span><span class="node terminal">Terminal</span><span class="node synthetic">Synthetic</span><span class="node special">Special (null / empty)</span></div><div id="results" class="results" hidden></div><div id="path" aria-live="polite"></div>
        """;

    private const string Script = """
        <script>
        (()=>{
        const {depth:initialDepth,nodes}=JSON.parse(document.getElementById('data').textContent);
        const tree=document.getElementById('tree'),hide=document.getElementById('hide'),pathEl=document.getElementById('path');
        let selected=null;

        // Build model: children lists, depth and stable IDs (nodes are in pre-order, so parents precede children)
        nodes.forEach((n,i)=>{n.i=i;n.id='node'+(i+1);n.c=[];n.e=n.e||'';n.d=n.d||[];n.depth=n.p<0?0:nodes[n.p].depth+1;if(n.p>=0)nodes[n.p].c.push(i)});
        const byId=new Map(nodes.map(n=>[n.id,n]));
        const labelOf=n=>n.l||'⟨empty text⟩';

        function el(tag,cls,text){const e=document.createElement(tag);if(cls)e.className=cls;if(text!==undefined)e.textContent=text;return e}

        // DOM is created lazily: a node's children are rendered the first time it is expanded
        function render(n){
          const isBranch=n.c.length>0,outer=el(isBranch?'details':'div',n.k==='special'?'special-entry':'');
          outer.id=n.id;
          const row=el(isBranch?'summary':'div','entry');
          row.append(el('span','twisty'));
          if(n.e)row.append(el('span','edge',n.e+' →'));
          const name=el('span','node '+n.k,labelOf(n));
          row.append(name);
          for(const d of n.d)row.append(el('span','data',d));
          row.append(el('span','id',n.id));
          if(isBranch){row.append(el('span','count','('+n.c.length+')'));outer.addEventListener('toggle',()=>{if(outer.open)ensureChildren(n)})}
          outer.append(row);
          name.addEventListener('click',e=>{e.preventDefault();e.stopPropagation();choose(n,false)});
          n.dom={outer,name,branch:null};
          return outer;
        }
        function ensureChildren(n){
          if(n.dom.branch||!n.c.length)return;
          const branch=el('div','branch');
          for(const ci of n.c)branch.append(render(nodes[ci]));
          n.dom.outer.append(branch);n.dom.branch=branch;
        }
        function setNodeOpen(n,open){if(!n.c.length)return;if(open)ensureChildren(n);n.dom.outer.open=open}

        function setOpen(limit){
          for(const n of nodes){if(n.dom&&n.c.length)setNodeOpen(n,n.depth<limit)}
          window.scrollTo(0,0);
        }

        function choose(n,reveal=true){
          const chain=[];for(let cur=n;cur;cur=cur.p>=0?nodes[cur.p]:null)chain.unshift(cur);
          if(reveal)for(const a of chain.slice(0,-1))setNodeOpen(a,true);
          if(!n.dom)return;
          if(selected)selected.classList.remove('selected');
          selected=n.dom.name;selected.classList.add('selected');
          pathEl.textContent=chain.map(c=>(c.e?c.e+' → ':'')+labelOf(c)).join(' / ');
          history.replaceState(null,'','#'+n.id);
          if(reveal){
            if(n.k==='special'&&hide.checked){hide.checked=false;document.body.classList.remove('hide-special')}
            requestAnimationFrame(()=>n.dom.outer.scrollIntoView({block:'center',inline:'nearest'}));
          }
        }

        tree.append(render(nodes[0]));
        setOpen(initialDepth);
        document.getElementById('expand').onclick=()=>{for(const n of nodes)if(n.c.length)setNodeOpen(n,true);window.scrollTo(0,0)};
        document.getElementById('collapse').onclick=()=>setOpen(0);
        document.getElementById('reset').onclick=()=>setOpen(initialDepth);
        hide.onchange=e=>document.body.classList.toggle('hide-special',e.target.checked);

        const search=document.getElementById('search'),results=document.getElementById('results');
        search.addEventListener('input',()=>{
          const q=search.value.trim().toLowerCase();
          results.replaceChildren();results.hidden=!q;if(!q)return;
          let count=0;
          for(const n of nodes){
            if([n.id,n.l,n.e,...n.d].some(x=>x.toLowerCase().includes(q))){
              if(++count<=100){const b=el('button','',n.id+' · '+labelOf(n)+(n.e?' · '+n.e:''));b.onclick=()=>{results.hidden=true;choose(n)};results.append(b)}
            }
          }
          results.prepend(el('p','',count+' matches'+(count>100?' (showing first 100)':'')));
        });
        search.addEventListener('keydown',e=>{
          if(e.key==='Escape'){search.value='';results.hidden=true;search.blur()}
          if(e.key==='Enter'){const b=results.querySelector('button');if(b)b.click()}
        });
        document.addEventListener('keydown',e=>{if(e.key==='/'&&document.activeElement!==search){e.preventDefault();search.focus();search.select()}});

        const fromHash=()=>{const n=byId.get(location.hash.slice(1));if(n)choose(n)};
        window.addEventListener('hashchange',fromHash);fromHash();
        })();
        </script>
        """;
}