mergeInto(LibraryManager.library, {
  StormCompareReport: function(ptr) {
    var r=JSON.parse(UTF8ToString(ptr));
    (window.__stormCompareResults||(window.__stormCompareResults=[])).push(r);
  },
  StormCompareManifest: function(ptr) {
    var s=window.__stormGPU;if(s){s.pending.forEach(function(q){GLctx.deleteQuery(q);});s.pending=[];}
    (window.__stormCompareManifests||(window.__stormCompareManifests=[])).push(JSON.parse(UTF8ToString(ptr)));
  },
  StormCompareGPU: function(action) {
    var gl=GLctx;
    if(!window.__stormGPU)window.__stormGPU={ext:gl.getExtension('EXT_disjoint_timer_query_webgl2'),pending:[],active:null,rejected:0};
    var s=window.__stormGPU;if(!s.ext)return;
    if(action===0){
      if(s.active||s.pending.length>=8)return;
      s.active=gl.createQuery();gl.beginQuery(s.ext.TIME_ELAPSED_EXT,s.active);
    }else if(s.active){gl.endQuery(s.ext.TIME_ELAPSED_EXT);s.pending.push(s.active);s.active=null;}
  },
  StormCompareGPURead: function() {
    var s=window.__stormGPU;if(!s||!s.ext)return -1;
    var gl=GLctx;
    if(gl.getParameter(s.ext.GPU_DISJOINT_EXT)){
      s.pending.forEach(function(q){gl.deleteQuery(q);});s.rejected+=s.pending.length;s.pending=[];return -2;
    }
    if(!s.pending.length||!gl.getQueryParameter(s.pending[0],gl.QUERY_RESULT_AVAILABLE))return -2;
    var q=s.pending.shift(),ms=gl.getQueryParameter(q,gl.QUERY_RESULT)/1e6;gl.deleteQuery(q);return ms;
  }
});
