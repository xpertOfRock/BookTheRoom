import { useParams } from "react-router-dom";
import ApartmentForm from "./ApartmentForm";

/** /apartments/:id/update (owner only) */
function UpdateApartmentForm() {
  const { id } = useParams();
  return <ApartmentForm apartmentId={id} />;
}

export default UpdateApartmentForm;
