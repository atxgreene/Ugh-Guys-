// The selection portraits use the actual game meshes. Render once into images,
// then release the temporary WebGL context before the match opens its renderer.
import * as THREE from 'three';
import { buildBuildingMesh, buildUnitMesh } from './models.js';

let portraits = null;
export function factionPortraits(factions) {
  if (portraits) return portraits;
  portraits = {};
  let renderer;
  try {
    renderer = new THREE.WebGLRenderer({ alpha: true, antialias: true });
    renderer.setSize(640, 340);
    renderer.setClearColor(0x000000, 0);
    renderer.outputColorSpace = THREE.SRGBColorSpace;
    renderer.toneMapping = THREE.ACESFilmicToneMapping;
    renderer.toneMappingExposure = 1.5;
    const camera = new THREE.PerspectiveCamera(34, 640 / 340, 0.1, 100);
    camera.position.set(12, 9, 17); camera.lookAt(0, 2.8, 0);
    for (const f of factions) {
      const scene = new THREE.Scene();
      scene.add(new THREE.HemisphereLight(0xe6eeff, 0x494040, 2.1));
      const key = new THREE.DirectionalLight(0xffe1b0, 4.2);
      key.position.set(-4, 10, 7); scene.add(key);
      const rim = new THREE.DirectionalLight(f.glow, 3.0);
      rim.position.set(6, 5, -5); scene.add(rim);
      const floorGeo = new THREE.CylinderGeometry(5.5, 5.8, 0.25, 8);
      const floorMat = new THREE.MeshStandardMaterial({ color: 0x353139, roughness: 1 });
      const floor = new THREE.Mesh(floorGeo, floorMat); floor.position.y = -0.2; scene.add(floor);
      const building = buildBuildingMesh(f.buildings[f.main].model, f.color, f.glow, f.accent, f.glow2);
      building.position.set(-1.2, 0, -1.1); building.scale.setScalar(0.85); scene.add(building);
      const hero = Object.values(f.units).find(u => u.hero);
      const figure = buildUnitMesh(hero.model, f.color, f.glow, f.accent, f.glow2);
      figure.position.set(2.8, 0, 2.4); figure.rotation.y = 0.28; figure.scale.multiplyScalar(0.78); scene.add(figure);
      renderer.render(scene, camera);
      portraits[f.key] = renderer.domElement.toDataURL('image/png');
      floorGeo.dispose(); floorMat.dispose();
    }
  } finally {
    renderer?.dispose(); renderer?.forceContextLoss();
  }
  return portraits;
}
