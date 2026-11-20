"use strict";
(() => {
  class CombatBoundary {
    constructor(duration=10){this.duration=duration;this.reset();}
    reset(){this.elapsed=0;this.active=false;this.expired=false;}
    step(dt,inside,alive=true){
      if(inside||!alive){this.reset();return false;}
      if(this.expired)return false;
      this.active=true;this.elapsed+=Math.max(0,dt);
      if(this.elapsed+1e-7<this.duration)return false;
      this.elapsed=this.duration;this.active=false;this.expired=true;return true;
    }
    get remaining(){return Math.max(0,this.duration-this.elapsed);}
    get seconds(){return Math.ceil(this.remaining);}
  }
  globalThis.Valley??={};Valley.CombatBoundary=CombatBoundary;
  if(typeof module!=="undefined")module.exports=CombatBoundary;
})();
